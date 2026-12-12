using System.Net;
using System.Text.Json;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-1: a won quote becomes its job in the same transaction (spec 0009 requirement 1).</summary>
[Trait("Category", "Integration")]
public class JobConversionTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC1_WonQuote_CreatesJobWithQuoteFieldsAndNextNumber()
    {
        var organization = await factory.CreateOrganizationAsync("conversion");
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var quote = await sales.SentQuoteAsync(factory, organization.CustomerId, "Fabrika otomasyonu", 395000.50m);

        var closed = await sales.CloseQuoteAsync(quote, "WON");

        closed.StatusCode.ShouldBe(HttpStatusCode.OK, await closed.Content.ReadAsStringAsync(Ct));
        var won = await closed.ReadJsonAsync();
        var link = won.GetProperty("job");
        link.GetProperty("number").GetString().ShouldBe("IS-001");

        var job = await sales.GetJobAsync(link.GetProperty("id").GetGuid());
        job.GetProperty("number").GetString().ShouldBe("IS-001");
        job.GetProperty("title").GetString().ShouldBe("Fabrika otomasyonu");
        job.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(organization.CustomerId);
        job.GetProperty("responsible").GetProperty("fullName").GetString().ShouldStartWith("Sales");
        job.GetProperty("quote").GetProperty("id").GetGuid().ShouldBe(quote.GetProperty("id").GetGuid());
        job.GetProperty("quote").GetProperty("number").GetString().ShouldBe(quote.GetProperty("number").GetString());
        job.GetProperty("contractAmount").GetDecimal().ShouldBe(395000.50m);
        job.GetProperty("paymentTermDays").GetInt32().ShouldBe(30);
        job.GetProperty("status").GetString().ShouldBe("ACTIVE");
        job.GetProperty("hasPlan").GetBoolean().ShouldBeFalse();
        job.GetProperty("planItems").GetArrayLength().ShouldBe(0);
        job.GetProperty("planAmount").GetDecimal().ShouldBe(0m);
        job.GetProperty("planDifference").GetDecimal().ShouldBe(395000.50m);
        job.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("event").GetString()).ShouldBe(["JobCreated"]);

        // The next won quote of the organization gets the next number.
        var second = await sales.SentQuoteAsync(factory, organization.CustomerId, "İkinci iş", 1000m);
        var secondWon = await (await sales.CloseQuoteAsync(second, "WON")).ReadJsonAsync();
        secondWon.GetProperty("job").GetProperty("number").GetString().ShouldBe("IS-002");
    }

    [Fact]
    public async Task AC1_CurrentRevisionAmount_IsTheContract()
    {
        var organization = await factory.CreateOrganizationAsync("revision");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var quote = await owner.SentQuoteAsync(factory, organization.CustomerId, "Revizyonlu", 300000m);
        var revised = await (await owner.PostRevisionAsync(factory, quote, 395000m)).ReadJsonAsync();

        var won = await (await owner.CloseQuoteAsync(revised, "WON")).ReadJsonAsync();

        won.GetProperty("contractAmount").GetDecimal().ShouldBe(395000m);
        var job = await owner.GetJobAsync(won.GetProperty("job").GetProperty("id").GetGuid());
        job.GetProperty("contractAmount").GetDecimal().ShouldBe(395000m);
    }

    [Fact]
    public async Task AC1_TwoQuotesWonTogether_GetDistinctConsecutiveNumbers()
    {
        var organization = await factory.CreateOrganizationAsync("together");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var quotes = new List<JsonElement>();
        for (var i = 0; i < 6; i++)
        {
            quotes.Add(await owner.SentQuoteAsync(factory, organization.CustomerId, $"Eşzamanlı {i}", 1000m + i));
        }

        var responses = await Task.WhenAll(quotes.Select(q => owner.CloseQuoteAsync(q, "WON")));

        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        }

        var numbers = new List<string>();
        foreach (var response in responses)
        {
            numbers.Add((await response.ReadJsonAsync()).GetProperty("job").GetProperty("number").GetString()!);
        }

        numbers.Order(StringComparer.Ordinal).ShouldBe(Enumerable.Range(1, 6).Select(n => $"IS-{n:000}"));
        var list = await owner.GetJobListAsync();
        list.GetProperty("count").GetInt32().ShouldBe(6);
    }

    [Fact]
    public async Task AC1_JobCreationFails_QuoteStaysOpen()
    {
        var organization = await factory.CreateOrganizationAsync("failing");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var quote = await owner.SentQuoteAsync(factory, organization.CustomerId, "Başarısız dönüşüm", 5000m);

        // The number is taken inside the closing transaction and then the job creation fails: everything must roll back.
        using var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IJobNumberAllocator>();
            services.AddScoped<IJobNumberAllocator>(sp => new FailAfterNumberAllocator(ActivatorUtilities.CreateInstance<JobNumberAllocator>(sp)));
        }));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", await client.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));

        var response = await client.CloseQuoteAsync(quote, "WON");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var stored = await owner.GetQuoteAsync(quote.GetProperty("id").GetGuid());
        stored.GetProperty("status").GetString().ShouldBe("SENT");
        stored.GetProperty("closedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        stored.GetProperty("job").ValueKind.ShouldBe(JsonValueKind.Null);
        (await factory.QueryDatabaseAsync(context => context.Jobs.IgnoreQueryFilters().CountAsync(j => j.OrganizationId == organization.Id, Ct))).ShouldBe(0);
        (await factory.QueryDatabaseAsync(context => context.JobNumberCounters.IgnoreQueryFilters().CountAsync(c => c.OrganizationId == organization.Id, Ct))).ShouldBe(0);
        (await factory.EventsOfAsync(quote.GetProperty("id").GetGuid())).ShouldNotContain(e => e.Event == "Won");

        // The quote can still be won afterwards and gets IS-001: the failed number was returned.
        var again = await owner.CloseQuoteAsync(quote, "WON");
        (await again.ReadJsonAsync()).GetProperty("job").GetProperty("number").GetString().ShouldBe("IS-001");
    }

    [Fact]
    public async Task AC1_NoRouteCreatesDeletesOrEditsAJob()
    {
        var organization = await factory.CreateOrganizationAsync("noroute");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var job = await factory.AddJobAsync(organization, 150000m, "Dokunulmaz iş");

        // The routes: nothing under /api/jobs creates (POST on the collection), deletes, or replaces/patches a job by id.
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/jobs", StringComparison.Ordinal))
            .SelectMany(e => (e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? []).Select(m => (Method: m, Pattern: e.RoutePattern.RawText!)))
            .ToList();
        endpoints.ShouldNotBeEmpty();
        endpoints.ShouldNotContain(e => e.Pattern == "/api/jobs" && e.Method != "GET");
        endpoints.ShouldNotContain(e => e.Pattern == "/api/jobs/" && e.Method != "GET");
        endpoints.ShouldNotContain(e => e.Method == "DELETE");
        endpoints.ShouldNotContain(e => e.Method == "PATCH");
        endpoints.ShouldNotContain(e => e.Pattern == "/api/jobs/{id:guid}" && e.Method != "GET");

        // And the requests really are refused, whatever the body says, with nothing changed.
        var body = new { title = "Başka", contractAmount = 1m, customerId = Guid.NewGuid(), organizationId = Guid.NewGuid() };
        foreach (var (method, path) in new[]
        {
            (HttpMethod.Post, "/api/jobs"),
            (HttpMethod.Put, $"/api/jobs/{job.Id}"),
            (HttpMethod.Delete, $"/api/jobs/{job.Id}"),
            (HttpMethod.Patch, $"/api/jobs/{job.Id}"),
            (HttpMethod.Put, $"/api/jobs/{job.Id}/contract-amount"),
        })
        {
            var response = await owner.SendAsync(new HttpRequestMessage(method, path) { Content = System.Net.Http.Json.JsonContent.Create(body) }, Ct);
            ((int)response.StatusCode).ShouldBeInRange(400, 499, $"{method} {path}");
        }

        var stored = await owner.GetJobAsync(job.Id);
        stored.GetProperty("title").GetString().ShouldBe("Dokunulmaz iş");
        stored.GetProperty("contractAmount").GetDecimal().ShouldBe(150000m);
        stored.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(organization.CustomerId);
        (await owner.GetJobListAsync("status=all")).GetProperty("count").GetInt32().ShouldBe(1);
    }

    private sealed class FailAfterNumberAllocator(IJobNumberAllocator inner) : IJobNumberAllocator
    {
        public async Task<int> NextAsync(CancellationToken cancellationToken)
        {
            await inner.NextAsync(cancellationToken);
            throw new InvalidOperationException("Forced failure of the job creation (test).");
        }

        public Task<int> PeekNextAsync(CancellationToken cancellationToken) => inner.PeekNextAsync(cancellationToken);
    }
}
