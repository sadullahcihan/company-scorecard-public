using System.Globalization;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Seeding.DemoTopUps;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Requirement 16 / AC-14 (spec 0016): after the Development seed Bu çeyrek and Bu yıl show a filled band, and a second run adds nothing.</summary>
[Trait("Category", "Integration")]
public class TargetsDemoTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private Task RunTopUpAsync(params Guid[] organizationIds) =>
        factory.QueryDatabaseAsync(async context =>
        {
            await DemoTopUpRunner.RunAllAsync(context, factory.Clock, Ct, organizationIds);
            return 0;
        });

    private Task<(int Years, int Targets, int Events)> CountsAsync(Guid organizationId) =>
        factory.QueryDatabaseAsync(async context => (
            await context.TargetYears.IgnoreQueryFilters().CountAsync(t => t.OrganizationId == organizationId, Ct),
            await context.Targets.IgnoreQueryFilters().CountAsync(t => t.OrganizationId == organizationId, Ct),
            await context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationId, Ct)));

    [Theory]
    [InlineData("2026-12-10T09:00:00Z")] // an ordinary mid-quarter day
    [InlineData("2026-09-30T21:00:00Z")] // 1 Oct 00:00 local: first instant of Q4
    [InlineData("2026-12-31T21:00:00Z")] // 1 Jan 2027 00:00 local: first instant of the year
    public async Task AC14_Demo_FilledBand_SecondRunAddsNothing(string seedInstant)
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse(seedInstant, CultureInfo.InvariantCulture));
        var organization = await factory.CreateOrganizationAsync("tdemo");

        await RunTopUpAsync(organization.Id);

        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        foreach (var period in new[] { "quarter", "year" })
        {
            var band = (await owner.GetKarneAsync(period)).TargetOf();
            band.GetProperty("state").GetString().ShouldNotBe("NO_TARGET", $"{period} on {seedInstant}");
            band.Num("amount")!.Value.ShouldBeGreaterThan(0m, $"{period} on {seedInstant}");
            band.Int("percent").ShouldNotBeNull($"{period} on {seedInstant}");
            band.GetProperty("monthsWithoutTarget").GetArrayLength().ShouldBe(0, $"{period} on {seedInstant}");
            band.GetProperty("changedDuringPeriod").GetBoolean().ShouldBeTrue($"{period} on {seedInstant}");
        }

        // Every month of the previous and current year has a target; one change was recorded after its month began.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(factory.Clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).DateTime);
        foreach (var year in new[] { today.Year - 1, today.Year })
        {
            (await owner.GetTargetsAsync(year)).GetProperty("monthsWithTarget").GetInt32().ShouldBe(12, $"{year} on {seedInstant}");
        }

        var current = await owner.GetTargetsAsync(today.Year);
        current.GetProperty("history").EnumerateArray()
            .SelectMany(g => g.GetProperty("changes").EnumerateArray())
            .Count(c => c.GetProperty("afterMonthStart").GetBoolean())
            .ShouldBe(1, seedInstant);

        var first = await CountsAsync(organization.Id);
        first.ShouldBe((2, 24, first.Events));
        await RunTopUpAsync(organization.Id);
        (await CountsAsync(organization.Id)).ShouldBe(first);
    }

    [Fact]
    public void KeySortsLast_T18()
    {
        var keys = DemoTopUpRunner.Discover().Select(t => t.Key).ToList();

        // A-5: the past-collections top-up sorts directly after targets-v1, both after every earlier key.
        keys[^2].ShouldBe(TargetsV1DemoTopUp.MarkerKey);
        keys[^1].ShouldBe(TargetsCollectionsDemoTopUp.MarkerKey);
    }

    /// <summary>A-5 (VERIFY V1-6): Geçen yıl and the current year's months before the current quarter are not ₺0 after the seed.</summary>
    [Theory]
    [InlineData("2026-12-10T09:00:00Z")] // an ordinary mid-quarter day
    [InlineData("2026-09-30T21:00:00Z")] // 1 Oct 00:00 local: first instant of Q4
    [InlineData("2026-12-31T21:00:00Z")] // 1 Jan 2027 00:00 local: first instant of the year
    public async Task A5_Demo_PastMonthsCollected_NothingOverdueOrClosedAdded_SecondRunAddsNothing(string seedInstant)
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse(seedInstant, CultureInfo.InvariantCulture));
        var organization = await factory.CreateOrganizationAsync("tdemo-past");

        await RunTopUpAsync(organization.Id);

        var now = factory.Clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).DateTime);
        var quarterStart = new DateOnly(today.Year, ((today.Month - 1) / 3 * 3) + 1, 1);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // Every month of the previous year, and of the current year before the current quarter, has collected revenue.
        var previous = await owner.GetTargetsAsync(today.Year - 1);
        var current = await owner.GetTargetsAsync(today.Year);
        for (var month = 1; month <= 12; month++)
        {
            previous.MonthOf(month).Num("collected")!.Value.ShouldBeGreaterThan(0m, $"{today.Year - 1}-{month} on {seedInstant}");
            current.MonthOf(month).Num("previousYearCollected")!.Value.ShouldBeGreaterThan(0m, $"Geçen yıl {month} on {seedInstant}");
        }

        for (var month = 1; month < quarterStart.Month; month++)
        {
            current.MonthOf(month).Num("collected")!.Value.ShouldBeGreaterThan(0m, $"{today.Year}-{month} on {seedInstant}");
        }

        // The top-up's rows: nothing dated after today, nothing cancelled, every invoice fully collected before its due date
        // (so no overdue), and its job keeps an uninvoiced item (so it is not closed).
        var (quote, items, invoices, collections) = await factory.QueryDatabaseAsync(async context =>
        {
            var quote = await context.Quotes.IgnoreQueryFilters().SingleAsync(q => q.OrganizationId == organization.Id && q.ScopeNote == TargetsCollectionsDemoTopUp.ScopeNote, Ct);
            var job = await context.Jobs.IgnoreQueryFilters().SingleAsync(j => j.QuoteId == quote.Id, Ct);
            return (
                quote,
                await context.PlanItems.IgnoreQueryFilters().Where(p => p.JobId == job.Id).ToListAsync(Ct),
                await context.Invoices.IgnoreQueryFilters().Where(i => i.JobId == job.Id).ToListAsync(Ct),
                await context.Collections.IgnoreQueryFilters().Where(c => c.JobId == job.Id).ToListAsync(Ct));
        });
        quote.ClosedAt.ShouldNotBeNull();
        quote.ClosedAt!.Value.ShouldBeLessThan(now);
        items.Sum(i => i.Amount).ShouldBe(quote.ContractAmount!.Value);
        items.Count.ShouldBe(invoices.Count + 1);
        invoices.ShouldAllBe(i => i.InvoiceDate <= today && i.CancelledAt == null);
        collections.Count.ShouldBe(invoices.Count);
        collections.ShouldAllBe(c => c.CollectionDate < quarterStart && c.CancelledAt == null);
        foreach (var invoice in invoices)
        {
            var paid = collections.Where(c => c.InvoiceId == invoice.Id).ToList();
            paid.Sum(c => c.Amount).ShouldBe(invoice.Amount);
            paid.ShouldAllBe(c => c.CollectionDate >= invoice.InvoiceDate && c.CollectionDate <= invoice.DueDate);
        }

        (await owner.GetJobListAsync("status=closed")).GetProperty("count").GetInt32().ShouldBe(1, seedInstant);

        var first = await PastCountsAsync(organization.Id);
        await RunTopUpAsync(organization.Id);
        (await PastCountsAsync(organization.Id)).ShouldBe(first);
    }

    private Task<(int Quotes, int Jobs, int Invoices, int Collections, int Events)> PastCountsAsync(Guid organizationId) =>
        factory.QueryDatabaseAsync(async context => (
            await context.Quotes.IgnoreQueryFilters().CountAsync(q => q.OrganizationId == organizationId, Ct),
            await context.Jobs.IgnoreQueryFilters().CountAsync(j => j.OrganizationId == organizationId, Ct),
            await context.Invoices.IgnoreQueryFilters().CountAsync(i => i.OrganizationId == organizationId, Ct),
            await context.Collections.IgnoreQueryFilters().CountAsync(c => c.OrganizationId == organizationId, Ct),
            await context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationId, Ct)));
}
