using System.Net;
using System.Text.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-14 (spec 0010 requirement 11): Sales sees only expenses linked to jobs it is responsible for; everything else does not exist for it.</summary>
[Trait("Category", "Integration")]
public class ExpenseSalesScopeTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private sealed record Setup(TestOrganization Organization, Guid SalesId, SeededJob MyJob, SeededJob OthersJob, Guid General, Guid OnOthers, Guid OnMineKira, Guid OnMineMalzeme);

    private async Task<Setup> ArrangeAsync(string tag)
    {
        var organization = await factory.StartAsync(tag);
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var mine = await factory.AddJobAsync(organization, 1000m, "Benim işim", responsibleId: salesId);
        var others = await factory.AddJobAsync(organization, 2000m, "Başkasının işi");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");
        var general = await factory.AddExpenseAsync(organization, kira, 1000m, "2026-12-01", paidOn: "2026-12-01");
        var onOthers = await factory.AddExpenseAsync(organization, malzeme, 2000m, "2026-12-02", "TO_PAY", dueOn: "2026-12-03", jobId: others.Id);
        var onMineKira = await factory.AddExpenseAsync(organization, kira, 30m, "2026-12-03", paidOn: "2026-12-03", jobId: mine.Id);
        var onMineMalzeme = await factory.AddExpenseAsync(organization, malzeme, 40.40m, "2026-12-04", "TO_PAY", dueOn: "2026-12-05", jobId: mine.Id);
        return new Setup(organization, salesId, mine, others, general, onOthers, onMineKira, onMineMalzeme);
    }

    [Fact]
    public async Task AC14_SalesSeesOnlyExpensesOfOwnJobs_ListCountTotalsCategories()
    {
        var setup = await ArrangeAsync("scope-list");
        var sales = await factory.SignedInAsync(setup.Organization.SalesEmail);
        var owner = await factory.SignedInAsync(setup.Organization.OwnerEmail);

        var list = await sales.GetExpenseListAsync("period=month");
        var ownersList = await owner.GetExpenseListAsync("period=month");

        list.ExpenseIdsOf().ShouldBe([setup.OnMineMalzeme, setup.OnMineKira]);
        list.GetProperty("count").GetInt32().ShouldBe(2);
        var totals = list.GetProperty("totals");
        totals.GetProperty("count").GetInt32().ShouldBe(2);
        totals.GetProperty("total").GetRawText().ShouldBe("70.40");
        totals.GetProperty("paid").GetRawText().ShouldBe("30.00");
        totals.GetProperty("toPay").GetRawText().ShouldBe("40.40");
        totals.GetProperty("overdueAmount").GetRawText().ShouldBe("40.40");
        totals.GetProperty("byCategory").EnumerateArray().Select(c => c.GetProperty("amount").GetDecimal()).Sum().ShouldBe(70.40m);
        totals.GetProperty("byCategory").EnumerateArray().Select(c => c.GetProperty("name").GetString()).Order().ShouldBe(["Kira", "Malzeme"]);
        ownersList.GetProperty("count").GetInt32().ShouldBe(4);
        ownersList.GetProperty("totals").GetProperty("total").GetRawText().ShouldBe("3070.40");

        // Filters and search work inside the scope, never beyond it.
        (await sales.GetExpenseListAsync($"period=all&jobId={setup.OthersJob.Id}")).GetProperty("count").GetInt32().ShouldBe(0);
        (await sales.GetExpenseListAsync("period=all&search=kira")).ExpenseIdsOf().ShouldBe([setup.OnMineKira]);
        (await sales.GetExpenseListAsync("period=all&payment=overdue")).ExpenseIdsOf().ShouldBe([setup.OnMineMalzeme]);
    }

    [Fact]
    public async Task AC14_GeneralAndOthersJobs_Are404ById()
    {
        var setup = await ArrangeAsync("scope-byid");
        var sales = await factory.SignedInAsync(setup.Organization.SalesEmail);

        (await sales.GetExpenseAsync(setup.General)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await sales.GetExpenseAsync(setup.OnOthers)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var mine = await sales.GetExpenseAsync(setup.OnMineKira).ExpectAsync(HttpStatusCode.OK);
        mine.GetProperty("job").GetProperty("number").GetString().ShouldBe(setup.MyJob.Number);
    }

    [Fact]
    public async Task AC14_ReassignedJobAppearsForNewResponsible()
    {
        var setup = await ArrangeAsync("scope-reassign");
        var sales = await factory.SignedInAsync(setup.Organization.SalesEmail);
        (await sales.GetExpenseAsync(setup.OnOthers)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await factory.QueryDatabaseAsync(async context =>
        {
            var job = await context.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == setup.OthersJob.Id, Ct);
            job.ResponsibleUserId = setup.SalesId;
            await context.SaveChangesAsync(Ct);
            return 0;
        });

        (await sales.GetExpenseAsync(setup.OnOthers)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await sales.GetExpenseListAsync("period=month")).ExpenseIdsOf().ShouldContain(setup.OnOthers);
        (await sales.GetExpenseListAsync("period=month")).GetProperty("totals").GetProperty("total").GetRawText().ShouldBe("2070.40");
    }

    [Fact]
    public async Task AC14_GenelRequestReturnsNothing()
    {
        var setup = await ArrangeAsync("scope-genel");
        var sales = await factory.SignedInAsync(setup.Organization.SalesEmail);

        var general = await sales.GetExpenseListAsync("period=all&jobId=general");

        general.GetProperty("count").GetInt32().ShouldBe(0);
        general.GetProperty("items").GetArrayLength().ShouldBe(0);
        general.GetProperty("totals").GetProperty("total").GetDecimal().ShouldBe(0m);
        general.GetProperty("totals").GetProperty("byCategory").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task AC14_TheJobPickerOffersOnlyOwnJobs_AndAColleagueSeesTheirOwn()
    {
        var setup = await ArrangeAsync("scope-picker");
        var colleague = await factory.AddUserAsync(setup.Organization, Role.Sales, "colleague");
        var colleaguesJob = await factory.AddJobAsync(setup.Organization, 500m, "Meslektaşın işi", responsibleId: colleague.Id);
        var sales = await factory.SignedInAsync(setup.Organization.SalesEmail);
        var other = await factory.SignedInAsync(colleague.Email);

        var mine = await sales.GetAsync("/api/expenses/jobs", Ct).ExpectAsync(HttpStatusCode.OK);
        var theirs = await other.GetAsync("/api/expenses/jobs", Ct).ExpectAsync(HttpStatusCode.OK);

        mine.EnumerateArray().Select(j => j.GetProperty("id").GetGuid()).ShouldBe([setup.MyJob.Id]);
        theirs.EnumerateArray().Select(j => j.GetProperty("id").GetGuid()).ShouldBe([colleaguesJob.Id]);
        (await other.GetExpenseListAsync("period=all")).GetProperty("count").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC14_SalesHasNoWriteAction()
    {
        var setup = await ArrangeAsync("scope-nowrite");
        var sales = await factory.SignedInAsync(setup.Organization.SalesEmail);
        var kira = await factory.CategoryIdAsync(setup.Organization, "Kira");

        (await sales.PostExpenseAsync(Body(kira, jobId: setup.MyJob.Id))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await sales.DeleteExpenseAsync(setup.OnMineKira, 1)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await sales.PayExpenseAsync(setup.OnMineMalzeme, "2026-12-07", 1)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.ExpenseCountAsync(setup.Organization)).ShouldBe(4);
    }
}
