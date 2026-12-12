using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-16: another organization's jobs, plans, invoices, collections and events behave as if they do not exist.</summary>
[Trait("Category", "Integration")]
public class JobTenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CB8_OverdueJobCount_IgnoresOrganizationB()
    {
        factory.Clock.SetUtcNow(_now);
        var a = await factory.CreateOrganizationAsync("cb8-a");
        var b = await factory.CreateOrganizationAsync("cb8-b");
        await factory.AddJobAsync(a, 10000m, "A işi");
        var bOverdue = await factory.AddJobAsync(b, 20000m, "B geciken iş");
        await factory.AddInvoicedItemAsync(b, bOverdue, "B taksidi", 20000m, Date(2026, 10, 1), "B-GECIKEN-1", Date(2026, 10, 1));
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var ownerB = await factory.SignedInAsync(b.OwnerEmail);

        (await ownerA.GetJobListAsync("status=all")).GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(0);
        (await ownerB.GetJobListAsync("status=all")).GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC16_OrganizationA_CannotSeeBJobsPlansInvoicesCollectionsEvents_ById_Number_List_Count_Totals_Search()
    {
        factory.Clock.SetUtcNow(_now);
        var a = await factory.CreateOrganizationAsync("iso-a");
        var b = await factory.CreateOrganizationAsync("iso-b");
        var aJob = await factory.AddJobAsync(a, 10000m, "A işi");
        var bFirst = await factory.AddJobAsync(b, 20000m, "B gizli iş bir");
        var bSecond = await factory.AddJobAsync(b, 30000m, "B gizli iş iki");
        var bThird = await factory.AddJobAsync(b, 40000m, "B gizli iş üç"); // IS-003 exists only in B
        await factory.AddInvoicedItemAsync(b, bThird, "B taksidi", 40000m, Date(2026, 10, 1), "B-FATURA-9", Date(2026, 10, 1), 30, 500m);
        await factory.AddJobEventAsync(b, bThird, "PlanSaved", "gizli-detay", b.OwnerId, _now);
        await factory.AddJobEventAsync(a, aJob, "PlanSaved", "a-detayi", a.OwnerId, _now);
        var owner = await factory.SignedInAsync(a.OwnerEmail);

        // By id and by number (IS-003 is B's; A has only IS-001): 404, the same body as an unknown one.
        var unknown = await (await owner.GetAsync($"/api/jobs/{Guid.NewGuid()}", Ct)).ReadJsonAsync();
        foreach (var job in new[] { bFirst, bSecond, bThird })
        {
            var byId = await owner.GetAsync($"/api/jobs/{job.Id}", Ct);
            await byId.ShouldBeProblemAsync(HttpStatusCode.NotFound);
            (await byId.ReadJsonAsync()).GetRawText().ShouldBe(unknown.GetRawText());
        }

        (await owner.GetAsync($"/api/jobs/by-number/{bThird.Number}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.GetAsync($"/api/jobs/by-number/{bSecond.Number}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The number IS-001 means A's own job to A.
        var own = await (await owner.GetAsync("/api/jobs/by-number/IS-001", Ct)).ReadJsonAsync();
        own.GetProperty("id").GetGuid().ShouldBe(aJob.Id);

        // List, count, totals.
        var list = await owner.GetJobListAsync("status=all");
        list.IdsOf().ShouldBe([aJob.Id]);
        list.GetProperty("count").GetInt32().ShouldBe(1);
        list.GetProperty("totals").GetProperty("contractAmount").GetDecimal().ShouldBe(10000m);
        list.GetProperty("totals").GetProperty("invoicedAmount").GetDecimal().ShouldBe(0m);
        list.GetProperty("totals").GetProperty("collectedAmount").GetDecimal().ShouldBe(0m);
        list.GetProperty("totals").GetProperty("overdueAmount").GetDecimal().ShouldBe(0m);

        // Search finds nothing of B: title, customer, job number, invoice number.
        foreach (var term in new[] { "gizli", "B taksidi", "B-FATURA-9", "IS-003", "IS-002" })
        {
            (await owner.GetJobListAsync($"status=all&search={Uri.EscapeDataString(term)}")).GetProperty("count").GetInt32().ShouldBe(0, term);
        }

        (await owner.GetJobListAsync($"status=all&responsibleId={b.OwnerId}")).GetProperty("count").GetInt32().ShouldBe(0);

        // A's own detail carries only A's events and no plan, invoice or collection of B.
        var detail = await owner.GetJobAsync(aJob.Id);
        detail.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("detail").GetString()).ShouldBe(["a-detayi"]);
        detail.GetProperty("planItems").GetArrayLength().ShouldBe(0);

        // B's quote of the job is not A's either (the quote screen keeps its own 404).
        (await owner.GetAsync($"/api/quotes/{bThird.QuoteId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // B sees its own, all three, and none of A's.
        var ownerB = await factory.SignedInAsync(b.OwnerEmail);
        (await ownerB.GetJobListAsync("status=all")).GetProperty("count").GetInt32().ShouldBe(3);
        (await ownerB.GetAsync($"/api/jobs/{aJob.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AC16_InvoiceNumberOfB_DoesNotBlockOrRevealInA()
    {
        factory.Clock.SetUtcNow(_now);
        var a = await factory.CreateOrganizationAsync("inv-a");
        var b = await factory.CreateOrganizationAsync("inv-b");
        var bJob = await factory.AddJobAsync(b, 5000m, "B faturalı iş");
        await factory.AddInvoicedItemAsync(b, bJob, "Tek", 5000m, Date(2026, 10, 1), "FT-2026/001", Date(2026, 10, 1));
        var aJob = await factory.AddJobAsync(a, 7000m, "A işi");
        var owner = await factory.SignedInAsync(a.OwnerEmail);

        // B's number reveals nothing in A ...
        (await owner.GetJobListAsync("status=all&search=ft-2026/001")).GetProperty("count").GetInt32().ShouldBe(0);

        // ... and does not block the same number in A (the unique index is per organization, ignoring letter case).
        var aInvoice = await factory.AddInvoicedItemAsync(a, aJob, "Tek", 7000m, Date(2026, 10, 1), "FT-2026/001", Date(2026, 10, 2));
        aInvoice.InvoiceId.ShouldNotBe(Guid.Empty);
        (await owner.GetJobListAsync("status=all&search=ft-2026/001")).IdsOf().ShouldBe([aJob.Id]);

        // Within one organization the same number (any case) is refused by the database.
        var again = await factory.AddJobAsync(a, 100m, "A ikinci");
        var itemId = await factory.AddPlanItemAsync(a, again, "Tek", 100m, Date(2026, 12, 1));
        var duplicate = async () => await factory.AddInvoiceAsync(a, again, itemId, "ft-2026/001", Date(2026, 11, 1));
        var refused = await Should.ThrowAsync<NArchitecture.Core.CrossCuttingConcerns.Exception.Types.ValidationException>(duplicate);
        refused.Errors.ShouldHaveSingleItem().Property.ShouldBe("number"); // the DbContext's translation of the unique index
    }

    [Fact]
    public async Task AC16_OrganizationIdInBody_IsIgnored()
    {
        factory.Clock.SetUtcNow(_now);
        var a = await factory.CreateOrganizationAsync("body-a");
        var b = await factory.CreateOrganizationAsync("body-b");
        var aJob = await factory.AddJobAsync(a, 10000m, "A işi");
        await factory.AddJobAsync(b, 20000m, "B işi");
        var owner = await factory.SignedInAsync(a.OwnerEmail);

        // A query string cannot choose another tenant ...
        var list = await owner.GetJobListAsync($"status=all&organizationId={b.Id}");
        list.IdsOf().ShouldBe([aJob.Id]);

        // ... nor can a body that names one: the plan lands in A's job (stamped from the token), and B's job is untouched.
        var response = await owner.PutAsJsonAsync(
            $"/api/jobs/{aJob.Id}/plan",
            new
            {
                organizationId = b.Id,
                items = new[] { new { name = "Peşinat", type = "INSTALLMENT", expectedDate = "2026-12-31", amount = 10000m, organizationId = b.Id } },
                version = (await owner.GetJobAsync(aJob.Id)).GetProperty("version").GetUInt32(),
            },
            Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var stored = await factory.QueryDatabaseAsync(context =>
            context.PlanItems.IgnoreQueryFilters().AsNoTracking().Where(p => p.JobId == aJob.Id).ToListAsync(Ct));
        stored.ShouldHaveSingleItem().OrganizationId.ShouldBe(a.Id);
        (await factory.QueryDatabaseAsync(context => context.PlanItems.IgnoreQueryFilters().CountAsync(p => p.OrganizationId == b.Id, Ct))).ShouldBe(0);
    }

    [Fact]
    public async Task AC16_PlanWriteOnAnotherOrganizationsJob_Is404()
    {
        factory.Clock.SetUtcNow(_now);
        var a = await factory.CreateOrganizationAsync("write-a");
        var b = await factory.CreateOrganizationAsync("write-b");
        var bJob = await factory.AddJobAsync(b, 1000m, "B'nin işi");
        var bVersion = await (await factory.SignedInAsync(b.OwnerEmail)).VersionOfAsync(bJob.Id);
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);

        var unknown = await ownerA.SavePlanAsync(Guid.NewGuid(), [Item("Tek", 1000m)], bVersion);
        var foreign = await ownerA.SavePlanAsync(bJob.Id, [Item("Tek", 1000m)], bVersion);

        await foreign.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        (await foreign.ReadJsonAsync()).GetRawText().ShouldBe((await unknown.ReadJsonAsync()).GetRawText());
        (await (await factory.SignedInAsync(b.OwnerEmail)).GetJobAsync(bJob.Id)).GetProperty("hasPlan").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task AC16_MoneyWritesOnAnotherOrganizationsJob_Are404_AndSameNumberWorksInEach()
    {
        factory.Clock.SetUtcNow(_now);
        var a = await factory.CreateOrganizationAsync("money-a");
        var b = await factory.CreateOrganizationAsync("money-b");
        var aJob = await factory.AddJobAsync(a, 1000m, "A işi");
        var bJob = await factory.AddJobAsync(b, 1000m, "B işi");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var ownerB = await factory.SignedInAsync(b.OwnerEmail);
        var aItem = await ownerA.PlannedItemAsync(aJob.Id, "Tek", 1000m);
        var bItem = await ownerB.PlannedItemAsync(bJob.Id, "Tek", 1000m);
        var bInvoice = (await ownerB.InvoiceAsync(bJob.Id, bItem, "FT-ORTAK", "2026-12-01", 1000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Tek").GetProperty("id").GetGuid();
        var bCollection = (await ownerB.CollectAsync(bJob.Id, bInvoice, "2026-12-02", 100m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Tek").GetProperty("collections")[0].GetProperty("id").GetGuid();
        var bVersion = await ownerB.VersionOfAsync(bJob.Id);
        var aVersion = await ownerA.VersionOfAsync(aJob.Id);

        // Every money write by A on B's job (or B's ids under A's job) answers like an unknown id of the same kind, and changes nothing of B's.
        var unknownJob = await ownerA.CollectAsync(Guid.NewGuid(), Guid.NewGuid(), "2026-12-03", 100m, version: aVersion);
        var unknownInvoice = await ownerA.CollectAsync(aJob.Id, Guid.NewGuid(), "2026-12-03", 100m, version: aVersion);
        var unknownCollection = await ownerA.CancelCollectionAsync(aJob.Id, Guid.NewGuid(), "Gerekçe", aVersion);
        var unknownItem = await ownerA.InvoiceAsync(aJob.Id, Guid.NewGuid(), "FT-A9", "2026-12-01", 1000m, aVersion);
        var attempts = new (HttpResponseMessage Response, HttpResponseMessage Unknown)[]
        {
            (await ownerA.InvoiceAsync(bJob.Id, bItem, "FT-A1", "2026-12-01", 1000m, bVersion), unknownJob),
            (await ownerA.InvoiceAsync(aJob.Id, bItem, "FT-A2", "2026-12-01", 1000m, aVersion), unknownItem),
            (await ownerA.CollectAsync(bJob.Id, bInvoice, "2026-12-03", 100m, version: bVersion), unknownJob),
            (await ownerA.CollectAsync(aJob.Id, bInvoice, "2026-12-03", 100m, version: aVersion), unknownInvoice),
            (await ownerA.CancelInvoiceAsync(bJob.Id, bInvoice, "Gerekçe", bVersion), unknownJob),
            (await ownerA.CancelCollectionAsync(bJob.Id, bCollection, "Gerekçe", bVersion), unknownJob),
            (await ownerA.CancelCollectionAsync(aJob.Id, bCollection, "Gerekçe", aVersion), unknownCollection),
            (await ownerA.ChangeTermAsync(bJob.Id, 90, bVersion), unknownJob),
        };
        foreach (var (attempt, unknown) in attempts)
        {
            await attempt.ShouldBeProblemAsync(HttpStatusCode.NotFound);
            (await attempt.ReadJsonAsync()).GetRawText().ShouldBe((await unknown.ReadJsonAsync()).GetRawText());
        }

        var detailB = await ownerB.GetJobAsync(bJob.Id);
        detailB.GetProperty("version").GetUInt32().ShouldBe(bVersion);
        detailB.GetProperty("paymentTermDays").GetInt32().ShouldBe(30);
        detailB.InvoiceOf("Tek").GetProperty("cancelled").ValueKind.ShouldBe(JsonValueKind.Null);
        detailB.GetProperty("collectedAmount").GetRawText().ShouldBe("100.00");
        (await ownerA.GetJobAsync(aJob.Id)).GetProperty("version").GetUInt32().ShouldBe(aVersion);

        // B's invoice number blocks nothing in A (and A's use of it shows nothing of B).
        (await ownerA.InvoiceAsync(aJob.Id, aItem, "ft-ortak", "2026-12-01", 1000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }
}
