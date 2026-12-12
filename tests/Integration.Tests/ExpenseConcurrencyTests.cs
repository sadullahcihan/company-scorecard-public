using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-10 (spec 0010 requirement 9): a stale version is a 409 "changed in the meantime"; nothing is lost or duplicated.</summary>
[Trait("Category", "Integration")]
public class ExpenseConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC10_CategoryRenameDelete_Stale409()
    {
        var organization = await factory.StartAsync("conc-category");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var seen = await owner.PostCategoryAsync("Ortak").ExpectAsync(HttpStatusCode.Created);

        // Finance renames first; the owner still holds the old version.
        await finance.RenameCategoryAsync(seen.IdOf(), "Ortak ad", seen.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        var staleRename = await owner.RenameCategoryAsync(seen.IdOf(), "Başka ad", seen.VersionOf());
        var staleDelete = await owner.DeleteCategoryAsync(seen.IdOf(), seen.VersionOf());

        foreach (var response in new[] { staleRename, staleDelete })
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Conflict);
            (await response.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Kategori bu arada değişti. Yenileyip yeniden deneyin.");
        }

        var current = await owner.CategoryNamedAsync("Ortak ad");
        (await owner.GetCategoriesAsync()).EnumerateArray().Count(c => c.IdOf() == seen.IdOf()).ShouldBe(1);
        current.IdOf().ShouldBe(seen.IdOf());
    }

    [Fact]
    public async Task AC10_StaleCategoryRename_IsA409_EvenWhenItsNameNowClashes()
    {
        // T-16: the stale caller must hear "changed in the meantime", not the name-taken message computed after the move.
        var organization = await factory.StartAsync("conc-category-t16");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.PostCategoryAsync("Birinci").ExpectAsync(HttpStatusCode.Created);
        await owner.RenameCategoryAsync(seen.IdOf(), "Ikinci", seen.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        var stale = await owner.RenameCategoryAsync(seen.IdOf(), "Kira", seen.VersionOf());

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AC10_SimultaneousCategoryRenames_OneWins_NothingDuplicated()
    {
        var organization = await factory.StartAsync("conc-category-race");
        var one = await factory.SignedInAsync(organization.OwnerEmail);
        var two = await factory.SignedInAsync(organization.FinanceEmail);
        var seen = await one.PostCategoryAsync("Yarış adı").ExpectAsync(HttpStatusCode.Created);

        var responses = await Task.WhenAll(
            one.RenameCategoryAsync(seen.IdOf(), "Birinci ad", seen.VersionOf()),
            two.RenameCategoryAsync(seen.IdOf(), "İkinci ad", seen.VersionOf()));

        responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        var entries = await factory.EventsOfRecordAsync(seen.IdOf());
        entries.Count(e => e.Event == "CategoryRenamed").ShouldBe(1);
        (await one.GetCategoriesAsync()).EnumerateArray().Count(c => c.IdOf() == seen.IdOf()).ShouldBe(1);
    }

    [Fact]
    public async Task AC10_StaleVersion_EditPayDelete_Gets409()
    {
        var organization = await factory.StartAsync("conc-stale");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var seen = await owner.CreateExpenseAsync(ToPayBody(kira, 100m, "2026-12-01", "2026-12-20"));

        // Finance edits first; the owner still holds the version they read.
        var current = await finance.PutExpenseAsync(seen.IdOf(), ToPayBody(kira, 150m, "2026-12-01", "2026-12-20"), seen.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        var staleEdit = await owner.PutExpenseAsync(seen.IdOf(), ToPayBody(kira, 999m, "2026-12-01", "2026-12-20"), seen.VersionOf());
        var stalePay = await owner.PayExpenseAsync(seen.IdOf(), "2026-12-07", seen.VersionOf());
        var staleDelete = await owner.DeleteExpenseAsync(seen.IdOf(), seen.VersionOf());

        foreach (var response in new[] { staleEdit, stalePay, staleDelete })
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Conflict);
            (await response.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Gider bu arada değişti. Yenileyip yeniden deneyin.");
        }

        // Nothing was lost: the first edit stands, nothing was added or removed.
        var after = await owner.GetExpenseAsync(seen.IdOf()).ExpectAsync(HttpStatusCode.OK);
        after.GetProperty("amount").GetRawText().ShouldBe("150.00");
        after.VersionOf().ShouldBe(current.VersionOf());
        (await factory.ExpenseCountAsync(organization)).ShouldBe(1);
        (await factory.EventsOfRecordAsync(seen.IdOf())).Select(e => e.Event).ShouldBe(["ExpenseCreated", "ExpenseUpdated"]);
    }

    [Fact]
    public async Task AC10_StaleCaller_HearsConflict_NotABusinessMessage()
    {
        // T-16: marking an already paid expense paid is a 400 for a fresh caller, but a stale caller is told "changed in the meantime".
        var organization = await factory.StartAsync("conc-t16");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var seen = await owner.CreateExpenseAsync(ToPayBody(kira, 100m, "2026-12-01", "2026-12-20"));
        var paid = await finance.PayExpenseAsync(seen.IdOf(), "2026-12-05", seen.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        var stale = await owner.PayExpenseAsync(seen.IdOf(), "2026-12-06", seen.VersionOf());
        var fresh = await owner.PayExpenseAsync(seen.IdOf(), "2026-12-06", paid.VersionOf());

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        fresh.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AC10_SimultaneousEdits_OneWins_NothingDuplicated()
    {
        var organization = await factory.StartAsync("conc-race");
        var one = await factory.SignedInAsync(organization.OwnerEmail);
        var two = await factory.SignedInAsync(organization.FinanceEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var seen = await one.CreateExpenseAsync(ToPayBody(kira, 100m, "2026-12-01", "2026-12-20"));

        var responses = await Task.WhenAll(
            one.PutExpenseAsync(seen.IdOf(), ToPayBody(kira, 111m, "2026-12-01", "2026-12-20"), seen.VersionOf()),
            two.PutExpenseAsync(seen.IdOf(), ToPayBody(kira, 222m, "2026-12-01", "2026-12-20"), seen.VersionOf()));

        responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await factory.ExpenseCountAsync(organization)).ShouldBe(1);
        (await factory.EventsOfRecordAsync(seen.IdOf())).Count(e => e.Event == "ExpenseUpdated").ShouldBe(1);
        var amount = (await one.GetExpenseAsync(seen.IdOf()).ExpectAsync(HttpStatusCode.OK)).GetProperty("amount").GetDecimal();
        new[] { 111m, 222m }.ShouldContain(amount);
    }

    [Fact]
    public async Task AC10_SimultaneousPayAndDelete_OneWins_TheOtherIsRefused()
    {
        var organization = await factory.StartAsync("conc-pay-delete");
        var one = await factory.SignedInAsync(organization.OwnerEmail);
        var two = await factory.SignedInAsync(organization.FinanceEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var seen = await one.CreateExpenseAsync(ToPayBody(kira, 100m, "2026-12-01", "2026-12-20"));

        var pay = one.PayExpenseAsync(seen.IdOf(), "2026-12-05", seen.VersionOf());
        var delete = two.DeleteExpenseAsync(seen.IdOf(), seen.VersionOf());
        var responses = await Task.WhenAll(pay, delete);

        // One succeeds; the other is a 409 (or a 404 when it arrives after the row is gone): never both, never a 500.
        var succeeded = responses.Count(r => r.StatusCode is HttpStatusCode.OK or HttpStatusCode.NoContent);
        succeeded.ShouldBe(1);
        responses.Single(r => r.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.NoContent)).StatusCode.ShouldBeOneOf(HttpStatusCode.Conflict, HttpStatusCode.NotFound);
        var events = (await factory.EventsOfRecordAsync(seen.IdOf())).Select(e => e.Event).ToList();
        events.Count.ShouldBe(2);
        events[0].ShouldBe("ExpenseCreated");
    }
}
