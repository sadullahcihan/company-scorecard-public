using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-13 (plan side): two writes to one job — one wins, the other is told it changed in the meantime.</summary>
[Trait("Category", "Integration")]
public class JobConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string ConflictDetail = "İş bu arada değişti. Yenileyip yeniden deneyin.";

    [Fact]
    public async Task AC13_StaleVersion_409ChangedInTheMeantime()
    {
        var organization = await factory.CreateOrganizationAsync("stale");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var version = await owner.VersionOfAsync(job.Id);

        var first = await owner.SavePlanAsync(job.Id, [Item("İlk", 1000m)], version);
        first.StatusCode.ShouldBe(HttpStatusCode.OK, await first.Content.ReadAsStringAsync(Ct));
        var second = await finance.SavePlanAsync(job.Id, [Item("İkinci", 400m), Item("Üçüncü", 600m)], version);

        await second.ShouldBeProblemAsync(HttpStatusCode.Conflict);
        var problem = await second.ReadJsonAsync();
        problem.GetProperty("title").GetString().ShouldBe("Conflict");
        problem.GetProperty("detail").GetString().ShouldBe(ConflictDetail);

        // Nothing of the refused save exists: only the first plan, no extra event.
        var detail = await owner.GetJobAsync(job.Id);
        detail.GetProperty("planItems").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ShouldBe(["İlk"]);
        detail.GetProperty("history").EnumerateArray().Count(h => h.GetProperty("event").GetString() == "PlanSaved").ShouldBe(1);
    }

    [Fact]
    public async Task AC13_ParallelPlanSaves_OneSucceedsOther409()
    {
        var organization = await factory.CreateOrganizationAsync("parallel");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var version = await owner.VersionOfAsync(job.Id);

        var responses = await Task.WhenAll(
            owner.SavePlanAsync(job.Id, [Item("Sahip planı", 1000m)], version),
            finance.SavePlanAsync(job.Id, [Item("Finans planı", 1000m)], version));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(1);
        var detail = await owner.GetJobAsync(job.Id);
        detail.GetProperty("planItems").GetArrayLength().ShouldBe(1); // never both, never a merge
        detail.GetProperty("history").EnumerateArray().Count(h => h.GetProperty("event").GetString() == "PlanSaved").ShouldBe(1);
    }

    [Fact]
    public async Task AC13_MissingVersion_IsAFieldError()
    {
        var organization = await factory.CreateOrganizationAsync("no-version");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.PutAsJsonAsync($"/api/jobs/{job.Id}/plan", new { items = new[] { Item("Tek", 1000m) } }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync())["version"].ShouldBe(["Sürüm bilgisi gerekli."]);
    }

    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC13_ParallelCollections_OneSucceedsOther409_NeverBothExceedRemaining()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("parallel-collect");
        var job = await factory.AddJobAsync(organization, 100000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await owner.PlannedItemAsync(job.Id, "Tek", 100000m);
        var invoiceId = (await owner.InvoiceAsync(job.Id, itemId, "FT-PC", "2026-12-01", 100000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Tek").GetProperty("id").GetGuid();
        var version = await owner.VersionOfAsync(job.Id);

        // 60.000 + 60.000 exceeds the 100.000 remaining: they must never both succeed.
        var responses = await Task.WhenAll(
            owner.CollectAsync(job.Id, invoiceId, "2026-12-02", 60000m, version: version),
            finance.CollectAsync(job.Id, invoiceId, "2026-12-02", 60000m, version: version));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(1);
        var loser = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        (await loser.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(ConflictDetail);
        var detail = await owner.GetJobAsync(job.Id);
        detail.InvoiceOf("Tek").GetProperty("collections").GetArrayLength().ShouldBe(1); // no duplicate, none lost
        detail.GetProperty("collectedAmount").GetRawText().ShouldBe("60000.00");
        detail.GetProperty("history").EnumerateArray().Count(h => h.GetProperty("event").GetString() == "CollectionRecorded").ShouldBe(1);
    }

    [Fact]
    public async Task AC13_ParallelInvoicePlanTermCancel_OneWins409()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("parallel-mixed");
        var job = await factory.AddJobAsync(organization, 3000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var plan = await owner.SavedPlanAsync(job.Id, Item("A", 1000m, "2026-12-01"), Item("B", 1000m, "2026-12-10"), Item("C", 1000m, "2026-12-20"));
        var invoiceA = (await owner.InvoiceAsync(job.Id, plan.ItemNamed("A").GetProperty("id").GetGuid(), "FT-A", "2026-12-01", 1000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("A").GetProperty("id").GetGuid();
        var withCollection = await owner.CollectAsync(job.Id, invoiceA, "2026-12-02", 400m).ExpectAsync(HttpStatusCode.Created);
        var collectionId = withCollection.InvoiceOf("A").GetProperty("collections")[0].GetProperty("id").GetGuid();
        var ids = new[] { "A", "B", "C" }.Select(n => withCollection.ItemNamed(n).GetProperty("id").GetGuid()).ToArray();
        var version = await owner.VersionOfAsync(job.Id);

        var responses = await Task.WhenAll(
            owner.InvoiceAsync(job.Id, ids[1], "FT-B", "2026-12-03", 1000m, version),
            finance.SavePlanAsync(job.Id, [Item("A", 1000m, "2026-12-01", id: ids[0]), Item("B yeni ad", 1000m, "2026-12-10", id: ids[1]), Item("C", 1000m, "2026-12-20", id: ids[2])], version),
            owner.ChangeTermAsync(job.Id, 60, version),
            finance.CancelCollectionAsync(job.Id, collectionId, "Yanlış", version));

        responses.Count(r => r.IsSuccessStatusCode).ShouldBe(1, string.Join(",", responses.Select(r => (int)r.StatusCode)));
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);

        // Exactly one of the four changes exists: its event, and not the others'.
        var history = (await owner.GetJobAsync(job.Id)).GetProperty("history").EnumerateArray().Select(h => h.GetProperty("event").GetString()).ToList();
        history.Count(e => e is "InvoiceRecorded" or "PlanSaved" or "PaymentTermChanged" or "CollectionCancelled").ShouldBe(3); // the plan and the invoice recorded before, plus the one winner
    }

    [Fact]
    public async Task AC13_ParallelInvoicesOnSameItem_OneWins409()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("parallel-invoice");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);

        // Two invoices (different numbers) on one plan item from the same version: the database's one-active-invoice index
        // and the job's version check race, so the race is repeated; whichever fires, the loser gets a 409, never a 400 or a 500.
        for (var round = 0; round < 15; round++)
        {
            var job = await factory.AddJobAsync(organization, 1000m);
            var itemId = await owner.PlannedItemAsync(job.Id, "Tek", 1000m);
            var version = await owner.VersionOfAsync(job.Id);

            var responses = await Task.WhenAll(
                owner.InvoiceAsync(job.Id, itemId, $"FT-P{round}-A", "2026-12-01", 1000m, version),
                finance.InvoiceAsync(job.Id, itemId, $"FT-P{round}-B", "2026-12-01", 1000m, version));

            var codes = string.Join(",", responses.Select(r => (int)r.StatusCode));
            responses.Count(r => r.IsSuccessStatusCode).ShouldBe(1, $"round {round}: {codes}");
            // The loser is always a 409 (T-16): a stale version, or the unique index translated. Never the 400 "already invoiced",
            // which would be computed from data the loser never saw (a current-version duplicate is covered in JobInvoiceTests).
            responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(1, $"round {round}: {codes}");
            var detail = await owner.GetJobAsync(job.Id);
            detail.InvoiceOf("Tek").GetProperty("number").GetString().ShouldNotBeNull(); // exactly one active invoice on the item
            detail.GetProperty("history").EnumerateArray().Count(h => h.GetProperty("event").GetString() == "InvoiceRecorded").ShouldBe(1);
        }
    }

    [Fact]
    public async Task AC13_StaleVersion_EveryMoneyWrite_409ChangedInTheMeantime()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("stale-money");
        var job = await factory.AddJobAsync(organization, 2000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var plan = await owner.SavedPlanAsync(job.Id, Item("A", 1000m, "2026-12-01"), Item("B", 1000m, "2026-12-10"));
        var itemB = plan.ItemNamed("B").GetProperty("id").GetGuid();
        var invoiceA = (await owner.InvoiceAsync(job.Id, plan.ItemNamed("A").GetProperty("id").GetGuid(), "FT-A", "2026-12-01", 1000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("A").GetProperty("id").GetGuid();
        var collectionId = (await owner.CollectAsync(job.Id, invoiceA, "2026-12-02", 100m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("A").GetProperty("collections")[0].GetProperty("id").GetGuid();
        var stale = await owner.VersionOfAsync(job.Id);
        await owner.ChangeTermAsync(job.Id, 20, stale).ExpectAsync(HttpStatusCode.OK); // the job moves on: `stale` is now old

        var attempts = new[]
        {
            await owner.InvoiceAsync(job.Id, itemB, "FT-B", "2026-12-03", 1000m, stale),
            await owner.CollectAsync(job.Id, invoiceA, "2026-12-03", 100m, version: stale),
            await owner.CancelCollectionAsync(job.Id, collectionId, "Yanlış", stale),
            await owner.CancelInvoiceAsync(job.Id, invoiceA, "Yanlış", stale),
            await owner.ChangeTermAsync(job.Id, 50, stale),
        };

        foreach (var attempt in attempts)
        {
            await attempt.ShouldBeProblemAsync(HttpStatusCode.Conflict);
            (await attempt.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(ConflictDetail);
        }

        var detail = await owner.GetJobAsync(job.Id);
        detail.GetProperty("paymentTermDays").GetInt32().ShouldBe(20);
        detail.ItemNamed("B").GetProperty("invoices").GetArrayLength().ShouldBe(0);
        detail.InvoiceOf("A").GetProperty("collections").GetArrayLength().ShouldBe(1);
        detail.InvoiceOf("A").GetProperty("collections")[0].GetProperty("cancelled").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        detail.InvoiceOf("A").GetProperty("cancelled").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }
}
