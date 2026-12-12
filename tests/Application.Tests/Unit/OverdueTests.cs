using CompanyScorecard.Domain.Rules;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Requirement 8: overdue = remaining above zero and today after the due date; computed, never stored.</summary>
[Trait("Category", "Unit")]
public class OverdueTests
{
    [Theory]
    [InlineData("2026-11-28", "2026-11-27", 100, false, 0)] // the day before the due date
    [InlineData("2026-11-27", "2026-11-27", 100, false, 0)] // on the due date itself
    [InlineData("2026-11-27", "2026-11-28", 100, true, 1)] // one day late
    [InlineData("2026-11-27", "2026-12-07", 100, true, 10)]
    [InlineData("2026-11-27", "2026-12-07", 0, false, 0)] // fully collected stops being overdue
    [InlineData("2026-11-27", "2026-12-07", 0.01, true, 10)] // one kurus remaining is still overdue
    public void AC7_Overdue_Boundaries(string due, string today, double remaining, bool overdue, int days)
    {
        var dueDate = DateOnly.Parse(due, System.Globalization.CultureInfo.InvariantCulture);
        var todayDate = DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture);

        Overdue.IsOverdue(dueDate, (decimal)remaining, todayDate).ShouldBe(overdue);
        Overdue.DaysOverdue(dueDate, (decimal)remaining, todayDate).ShouldBe(days);
    }

    [Fact]
    public void DueDate_IsInvoiceDatePlusTerm()
    {
        Overdue.DueDate(new DateOnly(2026, 10, 28), 30).ShouldBe(new DateOnly(2026, 11, 27));
        Overdue.DueDate(new DateOnly(2026, 10, 28), 0).ShouldBe(new DateOnly(2026, 10, 28));
    }
}
