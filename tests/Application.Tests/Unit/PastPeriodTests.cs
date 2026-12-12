using CompanyScorecard.Application.Features.Expenses;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-12: a change is flagged when the month of the old or the new expense date is before the current month.</summary>
[Trait("Category", "Unit")]
public class PastPeriodTests
{
    private static readonly DateOnly _today = new(2026, 12, 7);

    private static DateOnly? Date(string? value) =>
        value is null ? null : DateOnly.ParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", false)] // current month, first day
    [InlineData("2026-12-07", "2026-12-07", false)]
    [InlineData("2026-11-30", "2026-11-30", true)]  // last day of the previous month
    [InlineData("2025-12-15", "2025-12-15", true)]  // same month number, earlier year
    [InlineData("2026-12-03", "2026-11-20", true)]  // moved into a closed month
    [InlineData("2026-11-20", "2026-12-03", true)]  // moved out of a closed month
    public void AC12_PastPeriodEditIsFlagged_CurrentMonthIsNot(string oldDate, string newDate, bool flagged) =>
        PastPeriod.IsPastPeriodEdit(Date(oldDate), Date(newDate), _today).ShouldBe(flagged);

    [Theory]
    [InlineData(null, "2026-12-03", false)] // create in the current month
    [InlineData(null, "2026-10-03", true)]  // a back-dated create changes a closed month
    [InlineData("2026-12-03", null, false)] // delete in the current month
    [InlineData("2026-10-03", null, true)]  // delete of an old expense
    public void AC12_CreateAndDeleteHaveOnlyOneDate(string? oldDate, string? newDate, bool flagged) =>
        PastPeriod.IsPastPeriodEdit(Date(oldDate), Date(newDate), _today).ShouldBe(flagged);

    [Fact]
    public void AC12_NoDates_IsNotFlagged() => PastPeriod.IsPastPeriodEdit(null, null, _today).ShouldBeFalse();

    [Fact]
    public void AC12_FirstDayOfTheNextMonth_FlagsThePreviousMonthAtOnce() =>
        PastPeriod.IsPastPeriodEdit(Date("2026-12-31"), Date("2026-12-31"), new DateOnly(2027, 1, 1)).ShouldBeTrue();
}
