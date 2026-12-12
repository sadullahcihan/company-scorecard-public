using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Seeding.DemoTopUps;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Requirement 14 / AC-12 and AC-8 (spec 0015): the demo data gives both cards non-zero figures on seed days, idempotently.</summary>
[Trait("Category", "Integration")]
public class KarneV2DemoTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private Task RunTopUpAsync(params Guid[] organizationIds) =>
        factory.QueryDatabaseAsync(async context =>
        {
            await DemoTopUpRunner.RunAllAsync(context, factory.Clock, Ct, organizationIds);
            return 0;
        });

    private Task<(int Collections, int Expenses, int Events)> CountsAsync(Guid organizationId) =>
        factory.QueryDatabaseAsync(async context => (
            await context.Collections.IgnoreQueryFilters().CountAsync(c => c.OrganizationId == organizationId, Ct),
            await context.Expenses.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationId, Ct),
            await context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationId, Ct)));

    [Theory]
    [InlineData("2026-12-09T09:00:00Z")] // an ordinary mid-quarter day
    [InlineData("2026-09-30T21:00:00Z")] // 1 Oct 00:00 local: first instant of Q4
    [InlineData("2026-12-31T21:00:00Z")] // 1 Jan 2027 00:00 local: first instant of the year
    public async Task AC12_Demo_NonZeroOnSeedDays_SecondRunAddsNothing(string seedInstant)
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse(seedInstant, System.Globalization.CultureInfo.InvariantCulture));
        var organization = await factory.CreateOrganizationAsync("v2demo");

        await RunTopUpAsync(organization.Id);

        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        foreach (var period in new[] { "quarter", "year" })
        {
            var karne = await owner.GetKarneAsync(period);
            karne.CashFlowOf().Money("collected").ShouldBeGreaterThan(0m, $"{period} collected on {seedInstant}");
            karne.CashFlowOf().Money("paidExpenses").ShouldBeGreaterThan(0m, $"{period} paid on {seedInstant}");
            karne.OverdueOf().Money("amount").ShouldBeGreaterThan(0m, $"overdue on {seedInstant}");
        }

        var first = await CountsAsync(organization.Id);
        await RunTopUpAsync(organization.Id);
        (await CountsAsync(organization.Id)).ShouldBe(first);
    }

    [Fact]
    public void KeySortsAfterBothDependencies_T18()
    {
        var keys = DemoTopUpRunner.Discover().Select(t => t.Key).ToList();

        keys.IndexOf(KarneV2DemoTopUp.MarkerKey).ShouldBeGreaterThan(keys.IndexOf(RevenueV1DemoTopUp.MarkerKey));
        keys.IndexOf(KarneV2DemoTopUp.MarkerKey).ShouldBeGreaterThan(keys.IndexOf(ExpensesV1DemoTopUp.MarkerKey));
    }

    [Fact]
    public async Task AC8_EqualsJobsListOverdue_OnSeededDemoData()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-12-09T09:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var organization = await factory.CreateOrganizationAsync("v2demo-agree");
        await RunTopUpAsync(organization.Id);

        foreach (var email in new[] { organization.OwnerEmail, organization.SalesEmail })
        {
            var client = await factory.SignedInAsync(email);
            var karne = await client.GetKarneAsync("quarter");
            var list = await client.GetJobListAsync("status=all&collection=overdue");

            karne.OverdueOf().Money("amount").ShouldBe(list.GetProperty("totals").GetProperty("overdueAmount").GetDecimal(), email);
            karne.OverdueOf().GetProperty("jobCount").GetInt32().ShouldBe(list.GetProperty("count").GetInt32(), email);
        }
    }

    [Fact]
    public async Task AC12_Demo_TopUpWritesTheCollectionEvent_AndTouchesTheJob_T16()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-09-30T21:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var organization = await factory.CreateOrganizationAsync("v2demo-events");

        await RunTopUpAsync(organization.Id);

        var today = new DateOnly(2026, 10, 1);
        var (collection, events, job) = await factory.QueryDatabaseAsync(async context =>
        {
            var collection = await context.Collections.IgnoreQueryFilters().SingleAsync(c => c.OrganizationId == organization.Id && c.CollectionDate == today && c.Note!.Contains("Karne"), Ct);
            var events = await context.EventLogs.IgnoreQueryFilters().Where(e => e.EntityId == collection.JobId && e.Event == "CollectionRecorded").ToListAsync(Ct);
            var job = await context.Jobs.IgnoreQueryFilters().SingleAsync(j => j.Id == collection.JobId, Ct);
            return (collection, events, job);
        });

        events.ShouldContain(e => e.CreatedAt == collection.CreatedAt && e.Detail!.EndsWith("date=2026-10-01", StringComparison.Ordinal));
        job.LastChangedAt.ShouldBeGreaterThanOrEqualTo(collection.CreatedAt);
    }
}
