using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-13 (spec 0010 requirement 11): who may write and read expenses and categories; no session is 401.</summary>
[Trait("Category", "Integration")]
public class ExpenseAuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC13_Category_OwnerFinanceWrite_SalesViewer403_OnEveryWrite()
    {
        var organization = await factory.StartAsync("auth-categories");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var kira = await owner.CategoryNamedAsync("Kira");

        foreach (var email in new[] { organization.SalesEmail, organization.ViewerEmail })
        {
            var client = await factory.SignedInAsync(email);
            (await client.PostCategoryAsync("Yasak")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await client.RenameCategoryAsync(kira.IdOf(), "Yasak", kira.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await client.DeleteCategoryAsync(kira.IdOf(), kira.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // Nothing changed behind the 403s; the two writers can write.
        (await owner.CategoryNamedAsync("Kira")).VersionOf().ShouldBe(kira.VersionOf());
        (await owner.PostCategoryAsync("Sahibin")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await finance.PostCategoryAsync("Finansın")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC13_NoSession401_OnCategoryReadsAndWrites()
    {
        var anonymous = factory.CreateClient();

        (await anonymous.GetAsync("/api/expense-categories", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostCategoryAsync("X")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.RenameCategoryAsync(Guid.NewGuid(), "X", 1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteCategoryAsync(Guid.NewGuid(), 1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC13_Category_EveryRoleReads_SalesGetsNoCounts()
    {
        var organization = await factory.StartAsync("auth-category-reads");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 100m, "2026-12-01", paidOn: "2026-12-01");

        foreach (var email in new[] { organization.OwnerEmail, organization.FinanceEmail, organization.ViewerEmail })
        {
            var list = await (await factory.SignedInAsync(email)).GetCategoriesAsync();
            list.GetArrayLength().ShouldBe(6);
            list.EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Kira").GetProperty("expenseCount").GetInt32().ShouldBe(1);
        }

        // Sales needs the names for its filter, but a count per category would reveal overhead it cannot see.
        var sales = await (await factory.SignedInAsync(organization.SalesEmail)).GetCategoriesAsync();
        sales.GetArrayLength().ShouldBe(6);
        sales.EnumerateArray().ShouldAllBe(c => c.GetProperty("expenseCount").ValueKind == System.Text.Json.JsonValueKind.Null);
    }

    [Fact]
    public async Task AC13_OwnerFinanceWrite_SalesViewer403_OnEveryWrite()
    {
        var organization = await factory.StartAsync("auth-expenses");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var existing = await factory.AddExpenseAsync(organization, kira, 10m, "2026-12-01", "TO_PAY", dueOn: "2026-12-30");
        var version = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().Where(e => e.Id == existing).Select(e => e.Version).SingleAsync(Ct));

        foreach (var email in new[] { organization.SalesEmail, organization.ViewerEmail })
        {
            var client = await factory.SignedInAsync(email);
            (await client.PostExpenseAsync(Body(kira))).StatusCode.ShouldBe(HttpStatusCode.Forbidden, email);
            (await client.PutExpenseAsync(existing, Body(kira, 99m), version)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, email);
            (await client.PayExpenseAsync(existing, "2026-12-07", version)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, email);
            (await client.DeleteExpenseAsync(existing, version)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, email);
        }

        // Nothing changed behind the 403s (the refusal comes before validation, so even an invalid body is a 403 for them).
        (await factory.ExpenseCountAsync(organization)).ShouldBe(1);
        (await factory.EventsOfRecordAsync(existing)).ShouldBeEmpty();
        (await (await factory.SignedInAsync(organization.SalesEmail)).PostExpenseAsync(Body(kira, -1m))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        foreach (var email in new[] { organization.OwnerEmail, organization.FinanceEmail })
        {
            var client = await factory.SignedInAsync(email);
            var created = await client.CreateExpenseAsync(Body(kira, 5m));
            (await client.PutExpenseAsync(created.IdOf(), Body(kira, 6m), created.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.OK, email);
        }
    }

    [Fact]
    public async Task AC13_NoSession401()
    {
        var anonymous = factory.CreateClient();
        var id = Guid.NewGuid();

        (await anonymous.GetExpenseListResponseAsync("period=month")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetExpenseAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync("/api/expenses/jobs", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostExpenseAsync(Body(id))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PutExpenseAsync(id, Body(id), 1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PayExpenseAsync(id, "2026-12-07", 1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteExpenseAsync(id, 1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC13_ViewerReadsAllWithoutWriteActions()
    {
        var organization = await factory.StartAsync("auth-viewer");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var job = await factory.AddJobAsync(organization, 100m, "Hat");
        var general = await factory.AddExpenseAsync(organization, kira, 10m, "2026-12-01", paidOn: "2026-12-01");
        var onJob = await factory.AddExpenseAsync(organization, kira, 20m, "2026-12-02", paidOn: "2026-12-02", jobId: job.Id);
        var viewer = await factory.SignedInAsync(organization.ViewerEmail);

        var list = await viewer.GetExpenseListAsync("period=month");

        list.ExpenseIdsOf().ShouldBe([onJob, general]);
        list.GetProperty("totals").GetProperty("total").GetRawText().ShouldBe("30.00");
        (await viewer.GetExpenseAsync(general)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await viewer.GetAsync("/api/expenses/jobs", Ct).ExpectAsync(HttpStatusCode.OK)).GetArrayLength().ShouldBe(1);
        (await viewer.GetCategoriesAsync()).GetArrayLength().ShouldBe(6);
    }
}
