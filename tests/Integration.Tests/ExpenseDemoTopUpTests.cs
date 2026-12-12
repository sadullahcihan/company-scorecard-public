using System.Globalization;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Seeding.DemoTopUps;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-17 (spec 0010 requirement 17): the expenses demo top-up; every test works on organizations of its own.</summary>
[Trait("Category", "Integration")]
public class ExpenseDemoTopUpTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = DateTimeOffset.Parse("2026-12-07T09:00:00Z", CultureInfo.InvariantCulture);

    private Task RunAsync(params Guid[] organizationIds) =>
        factory.QueryDatabaseAsync(async context =>
        {
            await DemoTopUpRunner.RunAllAsync(context, factory.Clock, Ct, organizationIds);
            return 0;
        });

    [Fact]
    public async Task AC17_TopUp_GivesSixMonths_AllCategories_PaidToPayAndOverdue()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("expdemo-six");

        await RunAsync(organization.Id);

        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var all = await owner.GetExpenseListAsync("period=all");
        var items = all.GetProperty("items").EnumerateArray().ToList();
        var totals = all.GetProperty("totals");

        totals.GetProperty("count").GetInt32().ShouldBeGreaterThan(20);
        var months = items.Select(i => i.GetProperty("expenseDate").GetString()![..7]).Distinct().ToList();
        months.Count.ShouldBe(6);
        totals.GetProperty("byCategory").GetArrayLength().ShouldBe(6);
        totals.GetProperty("toPay").GetDecimal().ShouldBeGreaterThan(0m);
        totals.GetProperty("paid").GetDecimal().ShouldBeGreaterThan(0m);
        totals.GetProperty("overdueCount").GetInt32().ShouldBeGreaterThan(0);
        (totals.GetProperty("paid").GetDecimal() + totals.GetProperty("toPay").GetDecimal()).ShouldBe(totals.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task AC17_SecondRun_AddsNothing_AndOtherOrganizationsAreUntouched()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("expdemo-twice");
        var other = await factory.CreateOrganizationAsync("expdemo-other");

        await RunAsync(organization.Id);
        var first = await factory.ExpenseCountAsync(organization);
        await RunAsync(organization.Id);

        first.ShouldBeGreaterThan(0);
        (await factory.ExpenseCountAsync(organization)).ShouldBe(first);
        (await factory.ExpenseCountAsync(other)).ShouldBe(0);
    }

    [Fact]
    public async Task AC17_ExistingExpenses_AreLeftAsTheyAre()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("expdemo-existing");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 10m, "2026-12-01", paidOn: "2026-12-01");

        await RunAsync(organization.Id);

        (await factory.ExpenseCountAsync(organization)).ShouldBe(1);
    }

    [Fact]
    public async Task AC17_ExpensesLinkToJobsWhenTheyExist()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("expdemo-jobs");
        var job = await factory.AddJobAsync(organization, 1000m, "Var olan iş");

        await RunAsync(organization.Id);

        var linked = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organization.Id && e.JobId == job.Id, Ct));
        linked.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task AC17_WholeRunnerInRealOrder_LinksExpensesToRevenueV1Jobs_AndSalesSeesOwnJobExpenses()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("expdemo-order");

        // Every discovered top-up in the real (ordinal key) order: the jobs of revenue-v1 must exist before the expenses are made.
        await RunAsync(organization.Id);

        var linked = await factory.QueryDatabaseAsync(context =>
            context.Expenses.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organization.Id && e.JobId != null, Ct));
        linked.ShouldBeGreaterThan(0);

        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var ownJobExpenses = await factory.QueryDatabaseAsync(context =>
            (from expense in context.Expenses.IgnoreQueryFilters()
             join job in context.Jobs.IgnoreQueryFilters() on expense.JobId equals job.Id
             where expense.OrganizationId == organization.Id && job.ResponsibleUserId == salesId
             select expense.Id).CountAsync(Ct));
        ownJobExpenses.ShouldBeGreaterThan(0);

        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var list = await sales.GetExpenseListAsync("period=all");
        list.GetProperty("totals").GetProperty("count").GetInt32().ShouldBe(ownJobExpenses);
    }
}
