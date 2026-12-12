using System.Globalization;
using CompanyScorecard.Application.Features.Scorecard;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-5: periods are calendar periods of the organization's local dates; instants come from local midnight.</summary>
[Trait("Category", "Unit")]
public class ScorecardPeriodTests
{
    [Theory]
    [InlineData("month", "2026-12-07", "Aralık 2026", "2026-12-01", "2026-12-31")]
    [InlineData("month", "2026-02-28", "Şubat 2026", "2026-02-01", "2026-02-28")] // non-leap February
    [InlineData("month", "2028-02-10", "Şubat 2028", "2028-02-01", "2028-02-29")] // leap February
    [InlineData("month", "2026-01-01", "Ocak 2026", "2026-01-01", "2026-01-31")] // first day of the year
    [InlineData("month", "2026-11-30", "Kasım 2026", "2026-11-01", "2026-11-30")]
    [InlineData("quarter", "2026-12-07", "2026 4. çeyrek", "2026-10-01", "2026-12-31")]
    [InlineData("quarter", "2026-10-01", "2026 4. çeyrek", "2026-10-01", "2026-12-31")]
    [InlineData("quarter", "2026-09-30", "2026 3. çeyrek", "2026-07-01", "2026-09-30")]
    [InlineData("quarter", "2026-01-01", "2026 1. çeyrek", "2026-01-01", "2026-03-31")]
    [InlineData("quarter", "2026-05-15", "2026 2. çeyrek", "2026-04-01", "2026-06-30")]
    [InlineData("year", "2026-12-07", "2026 yılı", "2026-01-01", "2026-12-31")]
    [InlineData("year", "2026-01-01", "2026 yılı", "2026-01-01", "2026-12-31")]
    [InlineData("year", "2026-12-31", "2026 yılı", "2026-01-01", "2026-12-31")]
    public void AC5_Period_LabelsAndRanges(string key, string today, string label, string from, string to)
    {
        var period = ScorecardPeriod.Of(key, Date(today));

        period.Key.ShouldBe(key);
        period.Label.ShouldBe(label);
        period.From.ShouldBe(Date(from));
        period.To.ShouldBe(Date(to));
    }

    [Theory]
    [InlineData("month", true)]
    [InlineData("quarter", true)]
    [InlineData("year", true)]
    [InlineData("week", false)]
    [InlineData("Month", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AC5_Period_OnlyMonthQuarterYearAreKnown(string? key, bool expected) =>
        ScorecardPeriod.IsKnownKey(key).ShouldBe(expected);

    [Theory]
    [InlineData("2026-09-30", "2026-09-29T21:00:00+00:00")] // 00:00 local = 21:00 UTC the day before (UTC+3)
    [InlineData("2026-10-01", "2026-09-30T21:00:00+00:00")]
    [InlineData("2027-01-01", "2026-12-31T21:00:00+00:00")]
    public async Task AC5_StartOfDay_IsLocalMidnightInUtc(string date, string expectedUtc)
    {
        var calendar = CreateCalendar(DateTimeOffset.Parse("2026-12-07T09:00:00+00:00", CultureInfo.InvariantCulture));

        var start = await calendar.StartOfDayAsync(Date(date), TestContext.Current.CancellationToken);

        start.ShouldBe(DateTimeOffset.Parse(expectedUtc, CultureInfo.InvariantCulture));
        start.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public async Task AC5_StartOfDay_OneInstantBeforeIsTheOtherDay()
    {
        var calendar = CreateCalendar(DateTimeOffset.Parse("2026-12-07T09:00:00+00:00", CultureInfo.InvariantCulture));
        var ct = TestContext.Current.CancellationToken;

        var q4Start = await calendar.StartOfDayAsync(new DateOnly(2026, 10, 1), ct);

        (await calendar.ToLocalDateAsync(q4Start.AddTicks(-1), ct)).ShouldBe(new DateOnly(2026, 9, 30));
        (await calendar.ToLocalDateAsync(q4Start, ct)).ShouldBe(new DateOnly(2026, 10, 1));
    }

    internal static DateOnly Date(string text) => DateOnly.Parse(text, CultureInfo.InvariantCulture);

    internal static OrganizationCalendar CreateCalendar(DateTimeOffset now)
    {
        var organizationId = Guid.NewGuid();
        var organizations = Substitute.For<IOrganizationRepository>();
        organizations.GetByIdAsync(organizationId, Arg.Any<CancellationToken>())
            .Returns(new Organization { Id = organizationId, Name = "A", TimeZone = Organization.DefaultTimeZone });
        return new OrganizationCalendar(new TestCurrentUser(organizationId, Role.Owner), organizations, new FakeTimeProvider(now));
    }
}
