using CompanyScorecard.Application.Features.Quotes;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Tests.TestDoubles;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-8 / requirement 11: age and expiry use the organization's time zone (Europe/Istanbul, UTC+3) and the server clock.</summary>
[Trait("Category", "Unit")]
public class QuoteAgingTests
{
    private readonly Guid _organizationId = Guid.NewGuid();

    [Theory]
    [InlineData("2026-12-06T20:59:59+00:00", "2026-12-06")] // 23:59:59 in Istanbul
    [InlineData("2026-12-06T21:00:00+00:00", "2026-12-07")] // midnight in Istanbul
    [InlineData("2026-12-31T21:00:00+00:00", "2027-01-01")] // New Year in Istanbul
    public async Task AC8_QuoteAging_DayBoundaryInIstanbul(string utcInstant, string expectedLocalDate)
    {
        var calendar = CreateCalendar(DateTimeOffset.Parse(utcInstant, System.Globalization.CultureInfo.InvariantCulture));

        (await calendar.TodayAsync(TestContext.Current.CancellationToken)).ShouldBe(DateOnly.Parse(expectedLocalDate, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task AC8_QuoteAging_SendingDateIsLocal()
    {
        var calendar = CreateCalendar(DateTimeOffset.Parse("2026-12-10T09:00:00+00:00", System.Globalization.CultureInfo.InvariantCulture));
        var sentLateEvening = DateTimeOffset.Parse("2026-12-06T21:30:00+00:00", System.Globalization.CultureInfo.InvariantCulture); // 7 Dec 00:30 local

        var sentOn = await calendar.ToLocalDateAsync(sentLateEvening, TestContext.Current.CancellationToken);
        var today = await calendar.TodayAsync(TestContext.Current.CancellationToken);

        sentOn.ShouldBe(new DateOnly(2026, 12, 7));
        QuoteAging.AgeDays(sentOn, today).ShouldBe(3);
    }

    [Theory]
    [InlineData("2026-12-06", "2026-12-06", 0)]
    [InlineData("2026-12-06", "2026-12-07", 1)]
    [InlineData("2026-11-06", "2026-12-06", 30)]
    [InlineData("2026-12-08", "2026-12-06", 0)] // never negative
    public void AC8_QuoteAging_AgeIsWholeLocalDays(string start, string today, int expected) =>
        QuoteAging.AgeDays(DateOnly.Parse(start, System.Globalization.CultureInfo.InvariantCulture), DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture))
            .ShouldBe(expected);

    [Theory]
    [InlineData("2026-12-06", "2026-12-06", false)] // valid through the validity date itself
    [InlineData("2026-12-05", "2026-12-06", true)]
    [InlineData("2026-12-07", "2026-12-06", false)]
    public void AC8_QuoteAging_ExpiredOnlyAfterTheValidityDate(string validUntil, string today, bool expected) =>
        QuoteAging.IsExpired(DateOnly.Parse(validUntil, System.Globalization.CultureInfo.InvariantCulture), DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture))
            .ShouldBe(expected);

    private OrganizationCalendar CreateCalendar(DateTimeOffset now)
    {
        var organizations = Substitute.For<IOrganizationRepository>();
        organizations.GetByIdAsync(_organizationId, Arg.Any<CancellationToken>())
            .Returns(new Organization { Id = _organizationId, Name = "A", TimeZone = Organization.DefaultTimeZone });
        return new OrganizationCalendar(new TestCurrentUser(_organizationId, Role.Sales), organizations, new FakeTimeProvider(now));
    }
}
