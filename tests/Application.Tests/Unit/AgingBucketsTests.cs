using System.Globalization;
using CompanyScorecard.Application.Features.Quotes;
using CompanyScorecard.Application.Features.Scorecard;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-2: age buckets 0–30, 31–60, 61+ in whole Europe/Istanbul days, the same rule as the pipeline's age.</summary>
[Trait("Category", "Unit")]
public class AgingBucketsTests
{
    [Theory]
    [InlineData(0, "0-30")]
    [InlineData(30, "0-30")]
    [InlineData(31, "31-60")]
    [InlineData(60, "31-60")]
    [InlineData(61, "61+")]
    [InlineData(400, "61+")]
    public void AC2_AgingBuckets_OfAge_30Is0to30_31And60Are31to60_61Is61Plus(int ageDays, string bucket) =>
        AgingBuckets.OfAge(ageDays).ShouldBe(bucket);

    [Fact]
    public async Task AC2_AgingBuckets_CutOffsFollowLocalMidnight()
    {
        var calendar = ScorecardPeriodTests.CreateCalendar(DateTimeOffset.Parse("2026-12-07T09:00:00+00:00", CultureInfo.InvariantCulture));
        var ct = TestContext.Current.CancellationToken;
        var today = new DateOnly(2026, 12, 7);

        var cutOffs = AgingBuckets.CutOffsFor(today);
        var young = await calendar.StartOfDayAsync(cutOffs.YoungFrom, ct);
        var middle = await calendar.StartOfDayAsync(cutOffs.MiddleFrom, ct);

        cutOffs.YoungFrom.ShouldBe(new DateOnly(2026, 11, 7));
        cutOffs.MiddleFrom.ShouldBe(new DateOnly(2026, 10, 8));
        young.ShouldBe(DateTimeOffset.Parse("2026-11-06T21:00:00+00:00", CultureInfo.InvariantCulture)); // 7 Nov 00:00 local
        middle.ShouldBe(DateTimeOffset.Parse("2026-10-07T21:00:00+00:00", CultureInfo.InvariantCulture));

        // One instant before local midnight of today-30 is the 31-60 bucket, the midnight itself still 0-30.
        AgingBuckets.OfInstant(young, young, middle).ShouldBe(AgingBuckets.Young);
        AgingBuckets.OfInstant(young.AddTicks(-1), young, middle).ShouldBe(AgingBuckets.Middle);
        AgingBuckets.OfInstant(middle, young, middle).ShouldBe(AgingBuckets.Middle);
        AgingBuckets.OfInstant(middle.AddTicks(-1), young, middle).ShouldBe(AgingBuckets.Old);
    }

    [Theory]
    [InlineData("2026-12-07T09:00:00+00:00", "2026-11-06T20:59:59+00:00")] // sent 6 Nov 23:59:59 local, 31 days
    [InlineData("2026-12-07T09:00:00+00:00", "2026-11-06T21:00:00+00:00")] // sent 7 Nov 00:00:00 local, 30 days
    [InlineData("2026-12-07T09:00:00+00:00", "2026-10-07T20:59:59+00:00")] // 61 days
    [InlineData("2026-12-07T09:00:00+00:00", "2026-10-07T21:00:00+00:00")] // 60 days
    [InlineData("2026-12-06T21:00:00+00:00", "2026-11-06T21:00:00+00:00")] // now is 7 Dec 00:00 local: 30 days
    [InlineData("2026-12-06T20:59:59+00:00", "2026-11-06T21:00:00+00:00")] // now is 6 Dec 23:59:59 local: 29 days
    [InlineData("2026-12-07T09:00:00+00:00", "2026-12-07T08:00:00+00:00")] // sent today
    public async Task AC2_Buckets_AgreeWithQuoteAging(string now, string sentAt)
    {
        var calendar = ScorecardPeriodTests.CreateCalendar(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture));
        var ct = TestContext.Current.CancellationToken;
        var sent = DateTimeOffset.Parse(sentAt, CultureInfo.InvariantCulture);

        var today = await calendar.TodayAsync(ct);
        var viaAge = AgingBuckets.OfAge(QuoteAging.AgeDays(await calendar.ToLocalDateAsync(sent, ct), today));

        var cutOffs = AgingBuckets.CutOffsFor(today);
        var viaInstant = AgingBuckets.OfInstant(
            sent,
            await calendar.StartOfDayAsync(cutOffs.YoungFrom, ct),
            await calendar.StartOfDayAsync(cutOffs.MiddleFrom, ct));

        viaInstant.ShouldBe(viaAge);
    }
}
