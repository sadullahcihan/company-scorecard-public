using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-15 (spec 0009 requirement 14): Owner and Finance write, Viewer reads all, Sales reads only the jobs it is responsible for.</summary>
[Trait("Category", "Integration")]
public class JobAuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC15_OwnerAndFinance_WriteEveryEndpoint()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("writers");
        var ownerJob = await factory.AddJobAsync(organization, 1000m, "Sahip yazar");
        var financeJob = await factory.AddJobAsync(organization, 2000m, "Finans yazar");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);

        // Plan, invoice, collection, cancellation of both, payment term: each role, each on its own job.
        foreach (var (client, job, amount) in new[] { (owner, ownerJob, 1000m), (finance, financeJob, 2000m) })
        {
            var plan = await client.SavePlanAsync(job.Id, [Item("Tek", amount)]);
            plan.StatusCode.ShouldBe(HttpStatusCode.OK, await plan.Content.ReadAsStringAsync(Ct));
            var itemId = (await plan.ReadJsonAsync()).ItemNamed("Tek").GetProperty("id").GetGuid();

            var invoiced = await client.InvoiceAsync(job.Id, itemId, $"FT-{job.Number}", "2026-12-01", amount).ExpectAsync(HttpStatusCode.Created);
            var invoiceId = invoiced.InvoiceOf("Tek").GetProperty("id").GetGuid();
            var collected = await client.CollectAsync(job.Id, invoiceId, "2026-12-02", 100m).ExpectAsync(HttpStatusCode.Created);
            var collectionId = collected.InvoiceOf("Tek").GetProperty("collections")[0].GetProperty("id").GetGuid();
            await client.ChangeTermAsync(job.Id, 45).ExpectAsync(HttpStatusCode.OK);
            await client.CancelCollectionAsync(job.Id, collectionId, "Deneme").ExpectAsync(HttpStatusCode.OK);
            await client.CancelInvoiceAsync(job.Id, invoiceId, "Deneme").ExpectAsync(HttpStatusCode.OK);
        }

        // Finance writes a job whose responsible is someone else, too.
        var thirdJob = await factory.AddJobAsync(organization, 500m, "Sahibin başka işi");
        (await finance.SavePlanAsync(thirdJob.Id, [Item("Finans yazdı", 500m)])).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC15_SalesAndViewer_Get403OnEveryWrite()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("no-writers");
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var ownJob = await factory.AddJobAsync(organization, 1000m, "Satışçının kendi işi", responsibleId: salesId);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var viewer = await factory.SignedInAsync(organization.ViewerEmail);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // A refused write must not have changed anything, so give them real targets: a plan item, an invoice, a collection.
        var plan = await owner.SavedPlanAsync(ownJob.Id, Item("Önce", 400m, "2026-12-01"), Item("Sonra", 600m, "2026-12-20"));
        var planned = plan.ItemNamed("Sonra").GetProperty("id").GetGuid();
        var invoiceId = (await owner.InvoiceAsync(ownJob.Id, plan.ItemNamed("Önce").GetProperty("id").GetGuid(), "FT-S", "2026-12-01", 400m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Önce").GetProperty("id").GetGuid();
        var collected = await owner.CollectAsync(ownJob.Id, invoiceId, "2026-12-02", 100m).ExpectAsync(HttpStatusCode.Created);
        var collectionId = collected.InvoiceOf("Önce").GetProperty("collections")[0].GetProperty("id").GetGuid();
        var version = await owner.VersionOfAsync(ownJob.Id);

        var writes = new (string Name, Func<HttpClient, Task<HttpResponseMessage>> Send)[]
        {
            ("plan", c => c.SavePlanAsync(ownJob.Id, [Item("Tek", 1000m)], version)),
            ("invoice", c => c.InvoiceAsync(ownJob.Id, planned, "FT-X", "2026-12-03", 600m, version)),
            ("collection", c => c.CollectAsync(ownJob.Id, invoiceId, "2026-12-03", 50m, version: version)),
            ("cancel invoice", c => c.CancelInvoiceAsync(ownJob.Id, invoiceId, "Gerekçe", version)),
            ("cancel collection", c => c.CancelCollectionAsync(ownJob.Id, collectionId, "Gerekçe", version)),
            ("payment term", c => c.ChangeTermAsync(ownJob.Id, 90, version)),
        };

        foreach (var client in new[] { sales, viewer })
        {
            foreach (var (name, send) in writes)
            {
                var refused = await send(client);
                refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden, name);
                await refused.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
            }
        }

        // No role gets to know more by being refused: nothing changed (same version, same facts).
        var after = await owner.GetJobAsync(ownJob.Id);
        after.GetProperty("version").GetUInt32().ShouldBe(version);
        after.GetProperty("paymentTermDays").GetInt32().ShouldBe(30);
        after.GetProperty("collectedAmount").GetRawText().ShouldBe("100.00");
        after.GetProperty("planItems").GetArrayLength().ShouldBe(2);

        // No session at all: 401 on every write.
        var anonymous = factory.CreateClient();
        foreach (var (name, send) in writes)
        {
            (await send(anonymous)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, name);
        }
    }

    [Fact]
    public async Task AC15_Viewer_ReadsAll()
    {
        var organization = await factory.CreateOrganizationAsync("viewer-reads");
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var ownerJob = await factory.AddJobAsync(organization, 1000m, "Sahibin işi");
        var salesJob = await factory.AddJobAsync(organization, 2000m, "Satışçının işi", responsibleId: salesId);
        var viewer = await factory.SignedInAsync(organization.ViewerEmail);

        var list = await viewer.GetJobListAsync();

        list.GetProperty("count").GetInt32().ShouldBe(2);
        list.GetProperty("totals").GetProperty("contractAmount").GetDecimal().ShouldBe(3000m);
        (await viewer.GetJobAsync(ownerJob.Id)).GetProperty("number").GetString().ShouldBe(ownerJob.Number);
        (await viewer.GetAsync($"/api/jobs/by-number/{salesJob.Number}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Finance reads all as well.
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        (await finance.GetJobListAsync()).GetProperty("count").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AC15_Sales_ReadsOnlyOwnJobs_ListCountTotalsDetail()
    {
        var organization = await factory.CreateOrganizationAsync("sales-scope");
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var own1 = await factory.AddJobAsync(organization, 1000m, "Benim 1", responsibleId: salesId);
        var own2 = await factory.AddJobAsync(organization, 2500m, "Benim 2", responsibleId: salesId);
        var theirs = await factory.AddJobAsync(organization, 40000m, "Başkasının işi");
        await factory.AddInvoicedItemAsync(organization, theirs, "Tek", 40000m, JobTestData.Date(2026, 10, 1), "GIZLI-1", JobTestData.Date(2026, 10, 1), 30, 100m);
        var sales = await factory.SignedInAsync(organization.SalesEmail);

        var list = await sales.GetJobListAsync("status=all");

        list.NumbersOf().Order(StringComparer.Ordinal).ShouldBe(new[] { own1.Number, own2.Number }.Order(StringComparer.Ordinal));
        list.GetProperty("count").GetInt32().ShouldBe(2);
        var totals = list.GetProperty("totals");
        totals.GetProperty("contractAmount").GetDecimal().ShouldBe(3500m);
        totals.GetProperty("invoicedAmount").GetDecimal().ShouldBe(0m);
        totals.GetProperty("overdueAmount").GetDecimal().ShouldBe(0m);

        // Filters can only narrow the scope: another responsible, a search for a colleague's invoice number, finds nothing.
        var ownerId = await factory.UserIdAsync(organization.OwnerEmail);
        (await sales.GetJobListAsync($"status=all&responsibleId={ownerId}")).GetProperty("count").GetInt32().ShouldBe(0);
        (await sales.GetJobListAsync("status=all&search=GIZLI-1")).GetProperty("count").GetInt32().ShouldBe(0);
        (await sales.GetJobListAsync("collection=overdue")).GetProperty("count").GetInt32().ShouldBe(0);

        (await sales.GetJobAsync(own1.Id)).GetProperty("title").GetString().ShouldBe("Benim 1");
        (await sales.GetAsync($"/api/jobs/by-number/{own2.Number}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // The owner still sees all three.
        (await (await factory.SignedInAsync(organization.OwnerEmail)).GetJobListAsync("status=all")).GetProperty("count").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task AC15_SalesColleagueJob_Is404ByIdAndNumber()
    {
        var organization = await factory.CreateOrganizationAsync("colleague");
        var (colleagueId, _) = await factory.AddUserAsync(organization, Role.Sales, "colleague");
        var colleagueJob = await factory.AddJobAsync(organization, 9000m, "Meslektaşın işi", responsibleId: colleagueId);
        var sales = await factory.SignedInAsync(organization.SalesEmail);

        var byId = await sales.GetAsync($"/api/jobs/{colleagueJob.Id}", Ct);
        var byNumber = await sales.GetAsync($"/api/jobs/by-number/{colleagueJob.Number}", Ct);
        var unknownId = await sales.GetAsync($"/api/jobs/{Guid.NewGuid()}", Ct);
        var unknownNumber = await sales.GetAsync("/api/jobs/by-number/IS-999", Ct);

        await byId.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        await byNumber.ShouldBeProblemAsync(HttpStatusCode.NotFound);

        // The same answer as for a job that does not exist: nothing tells the two apart.
        var unknown = await unknownId.ReadJsonAsync();
        (await byId.ReadJsonAsync()).GetRawText().ShouldBe(unknown.GetRawText());
        (await byNumber.ReadJsonAsync()).GetRawText().ShouldBe((await unknownNumber.ReadJsonAsync()).GetRawText());

        // Her won quote shows no job link to Sales who is not responsible, but the owner sees it.
        var quoteAsSales = await sales.GetQuoteAsync(colleagueJob.QuoteId);
        quoteAsSales.GetProperty("job").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var quoteAsOwner = await owner.GetQuoteAsync(colleagueJob.QuoteId);
        quoteAsOwner.GetProperty("job").GetProperty("number").GetString().ShouldBe(colleagueJob.Number);
    }

    [Fact]
    public async Task AC15_NextNumber_IsForTheQuoteClosers()
    {
        var organization = await factory.CreateOrganizationAsync("next-number");
        await factory.AddJobAsync(organization);

        foreach (var email in new[] { organization.OwnerEmail, organization.SalesEmail })
        {
            var response = await (await factory.SignedInAsync(email)).GetAsync("/api/jobs/next-number", Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await response.ReadJsonAsync()).GetProperty("number").GetString().ShouldBe("IS-002");
        }

        foreach (var email in new[] { organization.FinanceEmail, organization.ViewerEmail })
        {
            (await (await factory.SignedInAsync(email)).GetAsync("/api/jobs/next-number", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // Advisory only: asking reserves nothing.
        (await (await (await factory.SignedInAsync(organization.OwnerEmail)).GetAsync("/api/jobs/next-number", Ct)).ReadJsonAsync())
            .GetProperty("number").GetString().ShouldBe("IS-002");
    }

    [Fact]
    public async Task AC15_NoSession_Is401OnEveryRead()
    {
        var client = factory.CreateClient();
        foreach (var path in new[] { "/api/jobs", $"/api/jobs/{Guid.NewGuid()}", "/api/jobs/by-number/IS-001", "/api/jobs/next-number" })
        {
            (await client.GetAsync(path, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
        }
    }
}
