using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-9 (spec 0010 requirement 8): a deleted expense is really removed, leaves every total, and is 404 afterwards.</summary>
[Trait("Category", "Integration")]
public class ExpenseDeleteTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC9_DeleteRemovesFromListAndTotals_Then404()
    {
        var organization = await factory.StartAsync("delete-removes");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var keep = await owner.CreateExpenseAsync(Body(kira, 100m));
        var gone = await owner.CreateExpenseAsync(ToPayBody(kira, 250.50m, dueOn: "2026-12-03"));

        var response = await owner.DeleteExpenseAsync(gone.IdOf(), gone.VersionOf());

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var list = await owner.GetExpenseListAsync();
        list.ExpenseIdsOf().ShouldBe([keep.IdOf()]);
        var totals = list.GetProperty("totals");
        totals.GetProperty("count").GetInt32().ShouldBe(1);
        totals.GetProperty("total").GetRawText().ShouldBe("100.00");
        totals.GetProperty("toPay").GetDecimal().ShouldBe(0m);
        totals.GetProperty("overdueCount").GetInt32().ShouldBe(0);
        totals.GetProperty("byCategory").EnumerateArray().Single().GetProperty("count").GetInt32().ShouldBe(1);
        (await owner.GetExpenseAsync(gone.IdOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.DeleteExpenseAsync(gone.IdOf(), gone.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await factory.ExpenseCountAsync(organization)).ShouldBe(1);
    }

    [Fact]
    public async Task AC9_CancelChangesNothing()
    {
        // Cancelling the confirmation sends nothing; a delete that is refused changes nothing either.
        var organization = await factory.StartAsync("delete-cancel");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var created = await owner.CreateExpenseAsync(Body(kira, 100m));

        var withoutVersion = await owner.DeleteExpenseAsync(created.IdOf(), null);
        var wrongVersion = await owner.DeleteExpenseAsync(created.IdOf(), created.VersionOf() + 1000);

        withoutVersion.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await withoutVersion.FieldErrorsAsync()).ShouldContainKey("Version");
        wrongVersion.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await owner.GetExpenseAsync(created.IdOf()).ExpectAsync(HttpStatusCode.OK)).VersionOf().ShouldBe(created.VersionOf());
        (await factory.EventsOfRecordAsync(created.IdOf())).Select(e => e.Event).ShouldBe(["ExpenseCreated"]);
    }

    [Fact]
    public async Task AC9_AnExpenseOfAnotherOrganization_IsNotDeleted_404()
    {
        var a = await factory.StartAsync("delete-foreign-a");
        var b = await factory.CreateOrganizationAsync("delete-foreign-b");
        var kiraOfB = await factory.CategoryIdAsync(b, "Kira");
        var ofB = await factory.AddExpenseAsync(b, kiraOfB, 5m, "2026-12-01", paidOn: "2026-12-01");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var version = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().Where(e => e.Id == ofB).Select(e => e.Version).SingleAsync(Ct));

        (await ownerA.DeleteExpenseAsync(ofB, version)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await factory.ExpenseCountAsync(b)).ShouldBe(1);
    }
}
