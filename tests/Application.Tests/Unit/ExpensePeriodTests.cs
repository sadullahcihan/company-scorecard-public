using CompanyScorecard.Application.Features.Expenses;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-6: the expense period filter is the Karne's calendar period plus "all"; an expense belongs by its expense date.</summary>
[Trait("Category", "Unit")]
public class ExpensePeriodTests
{
    private static DateOnly Date(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("month", "2026-12-07", "Aralık 2026", "2026-12-01", "2026-12-31")]
    [InlineData("quarter", "2026-12-07", "2026 4. çeyrek", "2026-10-01", "2026-12-31")]
    [InlineData("quarter", "2026-09-30", "2026 3. çeyrek", "2026-07-01", "2026-09-30")]
    [InlineData("year", "2026-12-07", "2026 yılı", "2026-01-01", "2026-12-31")]
    [InlineData("month", "2028-02-10", "Şubat 2028", "2028-02-01", "2028-02-29")]
    public void AC6_PeriodLabelsAndRanges(string key, string today, string label, string from, string to)
    {
        var period = ExpensePeriod.Of(key, Date(today));

        period.Key.ShouldBe(key);
        period.Label.ShouldBe(label);
        period.From.ShouldBe(Date(from));
        period.To.ShouldBe(Date(to));
    }

    [Fact]
    public void AC6_PeriodLabelsAndRanges_TumuHasNoDatesAndNoDateCondition()
    {
        var period = ExpensePeriod.Of("all", Date("2026-12-07"));

        period.Key.ShouldBe("all");
        period.Label.ShouldBe("Tüm zamanlar");
        period.From.ShouldBeNull();
        period.To.ShouldBeNull();
        period.Contains(Date("2020-01-01")).ShouldBeTrue();
        period.Contains(Date("2026-12-07")).ShouldBeTrue();
    }

    [Fact]
    public void AC6_Q3Q4Boundary_30Sep_01Oct()
    {
        var thirdQuarter = ExpensePeriod.Of("quarter", Date("2026-09-15"));
        var fourthQuarter = ExpensePeriod.Of("quarter", Date("2026-12-07"));

        thirdQuarter.Contains(Date("2026-09-30")).ShouldBeTrue();
        thirdQuarter.Contains(Date("2026-10-01")).ShouldBeFalse();
        fourthQuarter.Contains(Date("2026-09-30")).ShouldBeFalse();
        fourthQuarter.Contains(Date("2026-10-01")).ShouldBeTrue();
    }

    [Theory]
    [InlineData("2026-11-30", false)]
    [InlineData("2026-12-01", true)]
    [InlineData("2026-12-31", true)] // the last day is inclusive
    [InlineData("2027-01-01", false)]
    public void AC6_Month_ContainsItsFirstAndLastDay(string expenseDate, bool expected) =>
        ExpensePeriod.Of("month", Date("2026-12-07")).Contains(Date(expenseDate)).ShouldBe(expected);

    [Theory]
    [InlineData("month", true)]
    [InlineData("quarter", true)]
    [InlineData("year", true)]
    [InlineData("all", true)]
    [InlineData("week", false)]
    [InlineData("All", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AC6_OnlyMonthQuarterYearAllAreKnown(string? key, bool expected) =>
        ExpensePeriod.IsKnownKey(key).ShouldBe(expected);
}
