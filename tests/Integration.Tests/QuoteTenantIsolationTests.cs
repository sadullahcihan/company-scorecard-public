using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-10 (tenant isolation): organization A never sees, counts, changes or infers organization B's customers and quotes.</summary>
[Trait("Category", "Integration")]
public class QuoteTenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC10_CrossTenant_QuotesAndCustomers_Are404ByIdAndNumber()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var ownerA = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var salesB = await factory.SignedInAsAsync(SeededUsers.KuzeySales);
        var customerB = await factory.FirstCustomerIdAsync(SeededUsers.KuzeyName);
        var draftB = await salesB.CreateQuoteAsync(factory, customerB, "Gizli teklif B", 7777m);
        var sentB = await salesB.SentQuoteAsync(factory, customerB, "Gizli gönderilmiş B", 8888m);
        var draftId = draftB.GetProperty("id").GetGuid();
        var sentId = sentB.GetProperty("id").GetGuid();
        var numberB = sentB.GetProperty("number").GetString()!;
        var validUntil = factory.LocalDatePlus(30);

        // Reads by id and by (guessed or leaked) number: 404, with the very body an unknown id/number gets.
        var unknownById = await (await ownerA.GetAsync($"/api/quotes/{Guid.NewGuid()}", Ct)).ReadJsonAsync();
        var unknownByNumber = await (await ownerA.GetAsync("/api/quotes/by-number/TKF-1999-001", Ct)).ReadJsonAsync();
        foreach (var url in new[] { $"/api/quotes/{draftId}", $"/api/quotes/{sentId}", $"/api/quotes/by-number/{numberB}" })
        {
            var response = await ownerA.GetAsync(url, Ct);
            await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
            var body = await response.ReadJsonAsync();
            body.GetProperty("detail").GetString().ShouldBe(unknownById.GetProperty("detail").GetString());
            body.GetProperty("title").GetString().ShouldBe(unknownById.GetProperty("title").GetString());
            unknownByNumber.GetProperty("detail").GetString().ShouldBe(unknownById.GetProperty("detail").GetString());
        }

        // Every write on B's quote: 404 (valid bodies, B's real versions).
        var writes = new[]
        {
            await ownerA.PutAsJsonAsync($"/api/quotes/{draftId}", new { customerId = customerB, title = "Ele geçirildi", amount = 1m, validUntil, version = draftB.GetProperty("version").GetUInt32() }, Ct),
            await ownerA.PostAsJsonAsync($"/api/quotes/{draftId}/send", new { version = draftB.GetProperty("version").GetUInt32() }, Ct),
            await ownerA.PostAsJsonAsync($"/api/quotes/{sentId}/revisions", new { amount = 1m, validUntil, changeNote = "sızma", version = sentB.GetProperty("version").GetUInt32() }, Ct),
            await ownerA.PostAsJsonAsync($"/api/quotes/{sentId}/close", new { outcome = "WON", version = sentB.GetProperty("version").GetUInt32() }, Ct),
        };
        foreach (var response in writes)
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        }

        // A quote for B's customer: the customer does not exist for A.
        await (await ownerA.PostQuoteAsync(factory, customerB)).ShouldBeProblemAsync(HttpStatusCode.NotFound);

        // B's customer by id: read, update, delete — 404.
        await (await ownerA.GetAsync($"/api/customers/{customerB}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound);
        await (await ownerA.PutAsJsonAsync($"/api/customers/{customerB}", new { title = "Ele geçirildi", contact = (string?)null }, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound);
        await (await ownerA.DeleteAsync($"/api/customers/{customerB}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound);

        // Lists: A neither sees B's quotes nor counts them nor can search them.
        var customerA = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        await ownerA.CreateQuoteAsync(factory, customerA, "A'nın teklifi", 1000m);
        var ownQuotes = await factory.QuotesOfAsync(SeededUsers.BoreasName);
        var list = await (await ownerA.GetAsync("/api/quotes?status=all", Ct)).ReadJsonAsync();
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe(ownQuotes.Select(q => q.Id), ignoreOrder: true);
        list.GetProperty("count").GetInt32().ShouldBe(ownQuotes.Count);
        list.GetProperty("totalAmount").GetDecimal().ShouldBe(ownQuotes.Sum(q => q.Amount));
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldNotContain(draftId);
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldNotContain(sentId);
        foreach (var query in new[] { "search=Gizli", $"search={numberB}", "search=Kuzey", $"responsibleId={sentB.GetProperty("responsible").GetProperty("id").GetGuid()}" })
        {
            var found = await (await ownerA.GetAsync($"/api/quotes?status=all&{query}", Ct)).ReadJsonAsync();
            var foundIds = found.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
            foundIds.ShouldNotContain(draftId, query);
            foundIds.ShouldNotContain(sentId, query);
            // Numbers are per organization: A may own a quote with the same number as B's (the class shares
            // one database, so A's quotes from the other tests count). Only those may match, never B's.
            var ownMatches = query == $"search={numberB}" ? ownQuotes.Where(q => q.Number == numberB).ToList() : [];
            foundIds.ShouldBe(ownMatches.Select(q => q.Id), ignoreOrder: true, query);
            found.GetProperty("count").GetInt32().ShouldBe(ownMatches.Count, query);
            found.GetProperty("totalAmount").GetDecimal().ShouldBe(ownMatches.Sum(q => q.Amount), query);
        }

        // The responsible pick-list holds only A's users.
        var responsibles = await (await ownerA.GetAsync("/api/quotes/responsibles", Ct)).ReadJsonAsync();
        responsibles.EnumerateArray().Select(r => r.GetProperty("fullName").GetString()).ShouldBe(["Burcu Demir", "Selim Aydın"]);

        // B's data is untouched.
        var draftAfter = await salesB.GetQuoteAsync(draftId);
        draftAfter.GetProperty("title").GetString().ShouldBe("Gizli teklif B");
        draftAfter.GetProperty("status").GetString().ShouldBe("DRAFT");
        draftAfter.GetProperty("version").GetUInt32().ShouldBe(draftB.GetProperty("version").GetUInt32());
        var sentAfter = await salesB.GetQuoteAsync(sentId);
        sentAfter.GetProperty("status").GetString().ShouldBe("SENT");
        (await factory.RevisionsOfAsync(sentId)).Count.ShouldBe(1);
        (await factory.CustomersOfAsync(SeededUsers.KuzeyName)).ShouldContain(c => c.Id == customerB);
    }

    [Fact]
    public async Task CB13_LostReasonOfOrganizationB_NeverInAList()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var a = await factory.CreateOrganizationAsync("cb13-a");
        var b = await factory.CreateOrganizationAsync("cb13-b");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var salesB = await factory.SignedInAsync(b.SalesEmail);
        var lostB = await salesB.SentQuoteAsync(factory, b.CustomerId, "CB13 gizli kayıp B", 3333m);
        var ownA = await ownerA.SentQuoteAsync(factory, a.CustomerId, "CB13 kendi kaybım A", 1111m);
        await ownerA.CloseQuoteAsync(ownA, "LOST", "PRICE");
        await salesB.CloseQuoteAsync(lostB, "LOST", "TIMING");
        var lostBId = lostB.GetProperty("id").GetGuid();

        var list = await (await ownerA.GetAsync("/api/quotes?status=all", Ct)).ReadJsonAsync();
        var ids = list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        ids.ShouldNotContain(lostBId);
        ids.ShouldBe([ownA.GetProperty("id").GetGuid()]);
        list.GetProperty("items")[0].GetProperty("lostReason").GetString().ShouldBe("PRICE");
        list.GetRawText().ShouldNotContain("CB13 gizli kayıp B");
        (await (await ownerA.GetAsync("/api/quotes?status=all&search=gizli", Ct)).ReadJsonAsync()).GetProperty("count").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC10_OrganizationIdInBody_IsIgnoredForQuotes()
    {
        var salesA = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerA = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var organizationB = await factory.OrganizationIdAsync(SeededUsers.KuzeyName);
        var organizationA = await factory.OrganizationIdAsync(SeededUsers.BoreasName);

        var response = await salesA.PostAsJsonAsync(
            $"/api/quotes?organizationId={organizationB}",
            new { customerId = customerA, title = "Gövdede başka kurum", amount = 10m, validUntil = factory.LocalDatePlus(10), organizationId = organizationB, responsibleUserId = Guid.NewGuid() },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.ReadJsonAsync();
        var stored = (await factory.QuotesOfAsync(SeededUsers.BoreasName)).Single(q => q.Id == created.GetProperty("id").GetGuid());
        stored.OrganizationId.ShouldBe(organizationA);
        stored.ResponsibleUserId.ShouldBe(created.GetProperty("responsible").GetProperty("id").GetGuid());
        created.GetProperty("responsible").GetProperty("fullName").GetString().ShouldBe("Burcu Demir");
        (await factory.QuotesOfAsync(SeededUsers.KuzeyName)).ShouldNotContain(q => q.Id == stored.Id);
    }

    [Fact]
    public async Task AC10_EveryAppendOnlyRowOfAQuote_BelongsToItsOrganization()
    {
        var salesA = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var salesB = await factory.SignedInAsAsync(SeededUsers.KuzeySales);
        var organizationA = await factory.OrganizationIdAsync(SeededUsers.BoreasName);
        var organizationB = await factory.OrganizationIdAsync(SeededUsers.KuzeyName);

        var quoteA = await salesA.SentQuoteAsync(factory, await factory.FirstCustomerIdAsync(SeededUsers.BoreasName));
        var quoteB = await salesB.SentQuoteAsync(factory, await factory.FirstCustomerIdAsync(SeededUsers.KuzeyName));

        (await factory.RevisionsOfAsync(quoteA.GetProperty("id").GetGuid())).ShouldAllBe(r => r.OrganizationId == organizationA);
        (await factory.EventsOfAsync(quoteA.GetProperty("id").GetGuid())).ShouldAllBe(e => e.OrganizationId == organizationA);
        (await factory.RevisionsOfAsync(quoteB.GetProperty("id").GetGuid())).ShouldAllBe(r => r.OrganizationId == organizationB);
        (await factory.EventsOfAsync(quoteB.GetProperty("id").GetGuid())).ShouldAllBe(e => e.OrganizationId == organizationB);
    }

    [Fact]
    public async Task AC10_DbContextAsOrganizationA_SeesNoRowOfOrganizationB()
    {
        var salesB = await factory.SignedInAsAsync(SeededUsers.KuzeySales);
        var customerB = await factory.FirstCustomerIdAsync(SeededUsers.KuzeyName);
        await salesB.SentQuoteAsync(factory, customerB, "Süzgeç sınaması B", 4242m);
        var organizationA = await factory.OrganizationIdAsync(SeededUsers.BoreasName);
        var organizationB = await factory.OrganizationIdAsync(SeededUsers.KuzeyName);

        // Oracle: B's rows exist in every set (so "zero" below is the filter's doing, not an empty table).
        await factory.QueryDatabaseAsync(async oracle =>
        {
            (await oracle.Quotes.IgnoreQueryFilters().CountAsync(q => q.OrganizationId == organizationB, Ct)).ShouldBeGreaterThan(0);
            (await oracle.QuoteRevisions.IgnoreQueryFilters().CountAsync(r => r.OrganizationId == organizationB, Ct)).ShouldBeGreaterThan(0);
            (await oracle.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationB, Ct)).ShouldBeGreaterThan(0);
            (await oracle.QuoteNumberCounters.IgnoreQueryFilters().CountAsync(c => c.OrganizationId == organizationB, Ct)).ShouldBeGreaterThan(0);
            (await oracle.Customers.IgnoreQueryFilters().CountAsync(c => c.OrganizationId == organizationB, Ct)).ShouldBeGreaterThan(0);
            (await oracle.Users.IgnoreQueryFilters().CountAsync(u => u.OrganizationId == organizationB, Ct)).ShouldBeGreaterThan(0);
            return 0;
        });

        // A context as an organization-A user: every set queried directly, no join, holds none of B's rows.
        var options = new DbContextOptionsBuilder<ScorecardDbContext>().UseNpgsql(factory.ConnectionString).Options;
        await using var context = new ScorecardDbContext(options, new OrganizationUser(organizationA), TimeProvider.System);
        (await context.Quotes.CountAsync(q => q.OrganizationId == organizationB, Ct)).ShouldBe(0);
        (await context.QuoteRevisions.CountAsync(r => r.OrganizationId == organizationB, Ct)).ShouldBe(0);
        (await context.EventLogs.CountAsync(e => e.OrganizationId == organizationB, Ct)).ShouldBe(0);
        (await context.QuoteNumberCounters.CountAsync(c => c.OrganizationId == organizationB, Ct)).ShouldBe(0);
        (await context.Customers.CountAsync(c => c.OrganizationId == organizationB, Ct)).ShouldBe(0);
        (await context.Users.CountAsync(u => u.OrganizationId == organizationB, Ct)).ShouldBe(0);

        // And the unfiltered-by-predicate view of each set is A's alone.
        (await context.Quotes.AllAsync(q => q.OrganizationId == organizationA, Ct)).ShouldBeTrue();
        (await context.QuoteRevisions.AllAsync(r => r.OrganizationId == organizationA, Ct)).ShouldBeTrue();
        (await context.EventLogs.AllAsync(e => e.OrganizationId == organizationA, Ct)).ShouldBeTrue();
        (await context.QuoteNumberCounters.AllAsync(c => c.OrganizationId == organizationA, Ct)).ShouldBeTrue();
        (await context.Customers.AllAsync(c => c.OrganizationId == organizationA, Ct)).ShouldBeTrue();
        (await context.Users.AllAsync(u => u.OrganizationId == organizationA, Ct)).ShouldBeTrue();
    }

    private sealed class OrganizationUser(Guid organizationId) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public Guid? UserId { get; } = Guid.NewGuid();

        public Guid? OrganizationId { get; } = organizationId;

        public Role? Role => Domain.Enums.Role.Owner;

        public int? AccessVersion => 1;
    }
}
