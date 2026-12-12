using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-1 on PostgreSQL: creation, numbering per organization and year, concurrency.</summary>
[Trait("Category", "Integration")]
public class QuoteNumberingTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC1_SalesCreatesQuote_IsDraftR0WithNextNumberAndCreatorResponsible()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        await SetCounterAsync(SeededUsers.BoreasName, 2026, 46);
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        var response = await sales.PostQuoteAsync(factory, customerId, "Fabrika otomasyonu", 395000.50m, "Hat kontrol yazılımı");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var quote = await response.ReadJsonAsync();
        quote.GetProperty("number").GetString().ShouldBe("TKF-2026-047");
        quote.GetProperty("status").GetString().ShouldBe("DRAFT");
        quote.GetProperty("currentRevision").GetInt32().ShouldBe(0);
        quote.GetProperty("amount").GetDecimal().ShouldBe(395000.50m);
        quote.GetProperty("responsible").GetProperty("fullName").GetString().ShouldBe("Burcu Demir");
        quote.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(customerId);
        quote.GetProperty("ageDays").GetInt32().ShouldBe(0);
        quote.GetProperty("isExpired").GetBoolean().ShouldBeFalse();
        quote.GetProperty("closedAt").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        var revisions = quote.GetProperty("revisions").EnumerateArray().ToList();
        revisions.Count.ShouldBe(1);
        revisions[0].GetProperty("number").GetInt32().ShouldBe(0);
        revisions[0].GetProperty("isCurrent").GetBoolean().ShouldBeTrue();
        revisions[0].GetProperty("scopeNote").GetString().ShouldBe("Hat kontrol yazılımı");

        // The location header points at the created quote; the next one is 048.
        response.Headers.Location!.ToString().ShouldBe($"/api/quotes/{quote.GetProperty("id").GetGuid()}");
        var next = await sales.CreateQuoteAsync(factory, customerId, "İkinci");
        next.GetProperty("number").GetString().ShouldBe("TKF-2026-048");
    }

    [Fact]
    public async Task AC1_ConcurrentCreates_GetDistinctConsecutiveNumbers()
    {
        // A year no other test of this class uses: the numbers must run 001..010 with no gap and no duplicate.
        factory.Clock.SetUtcNow(new DateTimeOffset(2030, 5, 10, 9, 0, 0, TimeSpan.Zero));
        var sales = await factory.SignedInAsAsync(SeededUsers.KuzeySales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.KuzeyName);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => sales.PostQuoteAsync(factory, customerId, $"Eşzamanlı {i}")));

        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        }

        var numbers = new List<string>();
        foreach (var response in responses)
        {
            numbers.Add((await response.ReadJsonAsync()).GetProperty("number").GetString()!);
        }

        numbers.Order(StringComparer.Ordinal).ShouldBe(Enumerable.Range(1, 10).Select(n => $"TKF-2030-{n:000}"));
        var stored = (await factory.QuotesOfAsync(SeededUsers.KuzeyName)).Where(q => q.Year == 2030).Select(q => q.Number).ToList();
        stored.Distinct(StringComparer.Ordinal).Count().ShouldBe(10);
        (await CounterAsync(SeededUsers.KuzeyName, 2030)).ShouldBe(10);
    }

    [Fact]
    public async Task AC1_FirstQuoteOfNewIstanbulYear_Gets001()
    {
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        // 23:30 on 31 December in Istanbul (UTC+3) is still 2031 ...
        factory.Clock.SetUtcNow(new DateTimeOffset(2031, 12, 31, 20, 30, 0, TimeSpan.Zero));
        var before = await (await factory.SignedInAsAsync(SeededUsers.BoreasSales)).CreateQuoteAsync(factory, customerId, "Yıl sonu");
        before.GetProperty("number").GetString().ShouldBe("TKF-2031-001");

        // ... half an hour later it is 00:00 on 1 January 2032 there, though still 31 December in UTC.
        factory.Clock.SetUtcNow(new DateTimeOffset(2031, 12, 31, 21, 0, 0, TimeSpan.Zero));
        var after = await (await factory.SignedInAsAsync(SeededUsers.BoreasSales)).CreateQuoteAsync(factory, customerId, "Yıl başı");
        after.GetProperty("number").GetString().ShouldBe("TKF-2032-001");

        var again = await (await factory.SignedInAsAsync(SeededUsers.BoreasSales)).CreateQuoteAsync(factory, customerId, "Yıl başı 2");
        again.GetProperty("number").GetString().ShouldBe("TKF-2032-002");
    }

    [Fact]
    public async Task AC1_NumbersArePerOrganization()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2033, 3, 1, 9, 0, 0, TimeSpan.Zero));
        var salesA = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var salesB = await factory.SignedInAsAsync(SeededUsers.KuzeySales);
        var customerA = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var customerB = await factory.FirstCustomerIdAsync(SeededUsers.KuzeyName);

        var a1 = await salesA.CreateQuoteAsync(factory, customerA);
        var b1 = await salesB.CreateQuoteAsync(factory, customerB);
        var a2 = await salesA.CreateQuoteAsync(factory, customerA);
        var b2 = await salesB.CreateQuoteAsync(factory, customerB);

        a1.GetProperty("number").GetString().ShouldBe("TKF-2033-001");
        b1.GetProperty("number").GetString().ShouldBe("TKF-2033-001");
        a2.GetProperty("number").GetString().ShouldBe("TKF-2033-002");
        b2.GetProperty("number").GetString().ShouldBe("TKF-2033-002");
        (await CounterAsync(SeededUsers.BoreasName, 2033)).ShouldBe(2);
        (await CounterAsync(SeededUsers.KuzeyName, 2033)).ShouldBe(2);
    }

    [Fact]
    public async Task AC1_RefusedCreate_ReturnsItsNumber_NoGap()
    {
        // A create that fails after the number was taken (here: unknown customer is checked first, so use a
        // past validity date, which is checked before numbering) must not burn a number.
        factory.Clock.SetUtcNow(new DateTimeOffset(2034, 3, 1, 9, 0, 0, TimeSpan.Zero));
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        var first = await sales.CreateQuoteAsync(factory, customerId);
        var refused = await sales.PostAsJsonAsync(
            "/api/quotes", new { customerId, title = "Eski", amount = 10m, validUntil = factory.LocalDatePlus(-1) }, Ct);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var second = await sales.CreateQuoteAsync(factory, customerId);

        first.GetProperty("number").GetString().ShouldBe("TKF-2034-001");
        second.GetProperty("number").GetString().ShouldBe("TKF-2034-002");
    }

    private async Task SetCounterAsync(string organizationName, int year, int lastNumber)
    {
        var organizationId = await factory.OrganizationIdAsync(organizationName);
        await factory.QueryDatabaseAsync(async context =>
        {
            context.QuoteNumberCounters.Add(new QuoteNumberCounter { OrganizationId = organizationId, Year = year, LastNumber = lastNumber });
            return await context.SaveChangesAsync(Ct);
        });
    }

    private async Task<int> CounterAsync(string organizationName, int year)
    {
        var organizationId = await factory.OrganizationIdAsync(organizationName);
        return await factory.QueryDatabaseAsync(context =>
            context.QuoteNumberCounters.IgnoreQueryFilters().Where(c => c.OrganizationId == organizationId && c.Year == year).Select(c => c.LastNumber).SingleAsync());
    }
}
