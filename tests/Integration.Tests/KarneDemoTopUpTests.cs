using System.Globalization;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Seeding;
using CompanyScorecard.Persistence.Seeding.DemoTopUps;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// AC-11: the Karne demo top-up. Every test works on organizations of its own (or, for the existing-database test,
/// on Boreas alone, which no other test of this class touches) and restricts the runner to them, so no test depends on another.
/// </summary>
[Trait("Category", "Integration")]
public class KarneDemoTopUpTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static DateTimeOffset Utc(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);

    private Task RunTopUpAsync(params Guid[] organizationIds) =>
        factory.QueryDatabaseAsync(async context =>
        {
            await DemoTopUpRunner.RunAllAsync(context, factory.Clock, Ct, organizationIds);
            return 0;
        });

    private Task<List<Quote>> QuotesAsync(Guid organizationId) =>
        factory.QueryDatabaseAsync(context => context.Quotes.IgnoreQueryFilters().AsNoTracking().Where(q => q.OrganizationId == organizationId).ToListAsync(Ct));

    // The first day of a quarter, of a month and of a year, at local midnight, and an ordinary day.
    [Theory]
    [InlineData("2026-12-07T09:00:00Z")]
    [InlineData("2026-09-30T21:00:00Z")] // 1 Oct 00:00 local: first instant of Q4 and of October
    [InlineData("2026-11-30T21:00:00Z")] // 1 Dec 00:00 local: first instant of December
    [InlineData("2026-12-31T21:00:00Z")] // 1 Jan 2027 00:00 local: first instant of the year, quarter and month
    public async Task AC11_TopUp_GivesEveryPeriodWonAndLostOnSeedDay_AndEveryAgingBucket(string seedInstant)
    {
        factory.Clock.SetUtcNow(Utc(seedInstant));
        var organization = await factory.CreateOrganizationAsync("topup");

        await RunTopUpAsync(organization.Id);

        var client = await factory.SignedInAsync(organization.OwnerEmail);
        foreach (var period in new[] { "month", "quarter", "year" })
        {
            var karne = await client.GetKarneAsync(period);
            karne.GetProperty("won").GetProperty("count").GetInt32().ShouldBeGreaterThan(0, $"{period} won on {seedInstant}");
            karne.GetProperty("lost").GetProperty("count").GetInt32().ShouldBeGreaterThan(0, $"{period} lost on {seedInstant}");
            karne.GetProperty("abandoned").GetProperty("count").GetInt32().ShouldBeGreaterThan(0, $"{period} abandoned on {seedInstant}");
            karne.GetProperty("winRatePercent").ValueKind.ShouldNotBe(System.Text.Json.JsonValueKind.Null);
        }

        var open = (await client.GetKarneAsync("year")).GetProperty("open");
        open.GetProperty("count").GetInt32().ShouldBe(6);
        open.GetProperty("aging").EnumerateArray().ShouldAllBe(bucket => bucket.GetProperty("count").GetInt32() > 0);
        open.GetProperty("expiredCount").GetInt32().ShouldBeGreaterThanOrEqualTo(1);

        // Closings are spread over the last 12 months.
        var quotes = await QuotesAsync(organization.Id);
        var now = factory.Clock.GetUtcNow();
        // Plan 0016 A-5: the past-collections contract (closed two years back) is the targets top-up's, not part of this set.
        var closed = quotes.Where(q => q.ClosedAt is not null && q.ScopeNote != TargetsCollectionsDemoTopUp.ScopeNote).ToList();
        closed.Count(q => q.Status == QuoteStatus.Won).ShouldBeInRange(10, 12);
        closed.Count(q => q.Status == QuoteStatus.Lost).ShouldBeInRange(4, 6);
        closed.Count(q => q.Status == QuoteStatus.Abandoned).ShouldBeInRange(2, 4);
        closed.ShouldAllBe(q => q.ClosedAt <= now && q.ClosedAt >= now.AddMonths(-12));
        closed.Where(q => q.Status == QuoteStatus.Won).ShouldAllBe(q => q.ContractAmount == q.Amount);
        closed.Where(q => q.Status == QuoteStatus.Lost).ShouldAllBe(q => q.LostReason != null);
    }

    [Fact]
    public async Task AC11_OnExistingDatabase_AddsOnlyMissingSet_LeavesQuotesUnchanged()
    {
        factory.Clock.SetUtcNow(Utc("2026-12-07T09:00:00Z"));
        await factory.QueryDatabaseAsync(async context =>
        {
            await new DevelopmentDataSeeder(context, factory.Hasher).SeedDemoQuotesAsync(factory.Clock, Ct); // the spec 0006 demo quotes
            return 0;
        });
        var boreasId = await factory.OrganizationIdAsync(SeededUsers.BoreasName);
        var before = await QuotesAsync(boreasId);
        before.Count.ShouldBeGreaterThanOrEqualTo(12);
        var revisionsBefore = await RevisionsAsync(boreasId);
        var eventsBefore = await EventsAsync(boreasId);

        await RunTopUpAsync(boreasId);

        var after = await QuotesAsync(boreasId);
        after.Count.ShouldBeGreaterThan(before.Count);
        foreach (var original in before)
        {
            var current = after.Single(q => q.Id == original.Id);
            current.ShouldBeEquivalentTo(original, $"{original.Number} is unchanged");
        }

        (await RevisionsAsync(boreasId)).Where(r => revisionsBefore.Any(b => b.Id == r.Id)).Count().ShouldBe(revisionsBefore.Count);
        (await EventsAsync(boreasId)).Where(e => eventsBefore.Any(b => b.Id == e.Id)).Count().ShouldBe(eventsBefore.Count);
        after.Select(q => q.Number).Distinct(StringComparer.Ordinal).Count().ShouldBe(after.Count);

        // Only the missing set: the added quotes are exactly the top-up's 25, and the marker is one row
        // (plan 0016 A-5: plus the targets top-up's one past-collections contract).
        (after.Count(q => q.ScopeNote != TargetsCollectionsDemoTopUp.ScopeNote) - before.Count).ShouldBe(25);
        after.Count(q => q.ScopeNote == TargetsCollectionsDemoTopUp.ScopeNote).ShouldBe(1);
        (await MarkersAsync(boreasId)).ShouldBe(1);
    }

    [Fact]
    public async Task AC11_SecondRun_AddsNothing_NumbersStayUniqueSequential()
    {
        factory.Clock.SetUtcNow(Utc("2026-12-07T09:00:00Z"));
        var organization = await factory.CreateOrganizationAsync("topup2");
        await RunTopUpAsync(organization.Id);
        var firstQuotes = await QuotesAsync(organization.Id);
        var firstRevisions = (await RevisionsAsync(organization.Id)).Count;
        var firstEvents = (await EventsAsync(organization.Id)).Count;

        factory.Clock.SetUtcNow(Utc("2026-12-20T09:00:00Z")); // a later day changes nothing: the marker decides
        await RunTopUpAsync(organization.Id);

        var quotes = await QuotesAsync(organization.Id);
        quotes.Count.ShouldBe(firstQuotes.Count);
        (await RevisionsAsync(organization.Id)).Count.ShouldBe(firstRevisions);
        (await EventsAsync(organization.Id)).Count.ShouldBe(firstEvents);
        (await MarkersAsync(organization.Id)).ShouldBe(1);

        quotes.Select(q => q.Number).Distinct(StringComparer.Ordinal).Count().ShouldBe(quotes.Count);
        foreach (var year in quotes.GroupBy(q => q.Year))
        {
            year.Select(q => q.Number).Order(StringComparer.Ordinal).ShouldBe(Enumerable.Range(1, year.Count()).Select(n => $"TKF-{year.Key}-{n:000}"));
            var counter = await factory.QueryDatabaseAsync(c => c.QuoteNumberCounters.IgnoreQueryFilters().SingleAsync(x => x.OrganizationId == organization.Id && x.Year == year.Key, Ct));
            counter.LastNumber.ShouldBe(year.Count());
        }
    }

    [Fact]
    public async Task AC11_OutsideDevelopment_NoTopUpRuns()
    {
        // The host in Production: start-up neither migrates nor seeds, so nothing is added (counts taken before and after,
        // so the other tests' organizations in this class's database do not matter). An organization the top-up would
        // apply to (owner, sales, a customer, no marker) exists first, so a top-up running in Production would be seen.
        factory.Clock.SetUtcNow(Utc("2026-12-07T09:00:00Z"));
        var eligible = await factory.CreateOrganizationAsync("prod");
        (await MarkersAsync(eligible.Id)).ShouldBe(0);
        var before = await CountsAsync();
        await using var production = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        var response = await production.CreateClient().GetAsync("/api/scorecard/karne?period=quarter", Ct);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);

        (await CountsAsync()).ShouldBe(before);
        (await MarkersAsync(eligible.Id)).ShouldBe(0);
        (await QuotesAsync(eligible.Id)).ShouldBeEmpty();
    }

    private Task<(int Markers, int Quotes, int Events)> CountsAsync() =>
        factory.QueryDatabaseAsync(async context =>
            (await context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.EntityType == DemoTopUpRunner.MarkerEntityType, Ct),
             await context.Quotes.IgnoreQueryFilters().CountAsync(Ct),
             await context.EventLogs.IgnoreQueryFilters().CountAsync(Ct)));

    private Task<int> MarkersAsync(Guid organizationId) =>
        factory.QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationId && e.EntityType == DemoTopUpRunner.MarkerEntityType && e.Event == KarneV1DemoTopUp.MarkerKey, Ct));

    private Task<List<QuoteRevision>> RevisionsAsync(Guid organizationId) =>
        factory.QueryDatabaseAsync(context => context.QuoteRevisions.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrganizationId == organizationId).ToListAsync(Ct));

    private Task<List<EventLog>> EventsAsync(Guid organizationId) =>
        factory.QueryDatabaseAsync(context => context.EventLogs.IgnoreQueryFilters().AsNoTracking().Where(e => e.OrganizationId == organizationId && e.EntityType == "Quote").ToListAsync(Ct));
}

/// <summary>AC-11: the Development start-up runs the top-up after the base and quote seeds (the one initializer line).</summary>
[Trait("Category", "Integration")]
public class KarneDemoTopUpInitializerTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC11_DevelopmentInitializer_SeedsAndTopsUp_AndASecondStartAddsNothing()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-12-07T09:00:00Z", CultureInfo.InvariantCulture));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DevelopmentSeedPasswords.OwnerKey] = factory.OwnerPassword,
                [DevelopmentSeedPasswords.ViewerKey] = factory.ViewerPassword,
            })
            .Build();

        await factory.Services.InitializeDevelopmentDatabaseAsync(configuration, Ct);
        var first = await CountsAsync();
        await factory.Services.InitializeDevelopmentDatabaseAsync(configuration, Ct);

        // 13 spec 0006 demo quotes + 25 top-up quotes + 1 past-collections contract (plan 0016 A-5) per demo organization.
        first.Quotes.ShouldBe(2 * (13 + 25 + 1));
        first.Markers.ShouldBe(2 * DemoTopUpRunner.Discover().Count); // one marker per top-up (karne-v1, revenue-v1, …) per demo organization
        (await CountsAsync()).ShouldBe(first);

        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var karne = await owner.GetKarneAsync("quarter");
        karne.GetProperty("won").GetProperty("count").GetInt32().ShouldBeGreaterThan(0);
        karne.GetProperty("lost").GetProperty("count").GetInt32().ShouldBeGreaterThan(0);
    }

    private Task<(int Quotes, int Revisions, int Events, int Markers)> CountsAsync() =>
        factory.QueryDatabaseAsync(async (ScorecardDbContext context) =>
            (await context.Quotes.IgnoreQueryFilters().CountAsync(Ct),
             await context.QuoteRevisions.IgnoreQueryFilters().CountAsync(Ct),
             await context.EventLogs.IgnoreQueryFilters().CountAsync(Ct),
             await context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.EntityType == DemoTopUpRunner.MarkerEntityType, Ct)));
}
