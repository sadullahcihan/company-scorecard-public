using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-5: overdue is a to-pay expense whose due date is before today; computed, never stored.</summary>
[Trait("Category", "Unit")]
public class ExpenseOverdueTests
{
    private static DateOnly Date(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("2026-12-07", "2026-12-07", false, null)] // on the due date itself: not yet overdue
    [InlineData("2026-12-06", "2026-12-07", true, 1)]    // the day after
    [InlineData("2026-12-05", "2026-12-07", true, 2)]    // two days past due
    [InlineData("2026-10-30", "2026-12-07", true, 38)]   // an earlier month, counted to today
    [InlineData("2026-12-08", "2026-12-07", false, null)] // not due yet
    [InlineData("2026-12-31", "2027-01-01", true, 1)]    // across the year end
    public void AC5_DueOnDate_IsNotOverdue_DayAfter_IsOverdue_TwoDaysPast(string dueOn, string today, bool overdue, int? days)
    {
        ExpenseOverdue.IsOverdue(PaymentStatus.ToPay, Date(dueOn), Date(today)).ShouldBe(overdue);
        ExpenseOverdue.DaysPastDue(PaymentStatus.ToPay, Date(dueOn), Date(today)).ShouldBe(days);
    }

    [Theory]
    [InlineData("2026-12-05")]
    [InlineData("2020-01-01")]
    public void AC5_PaidIsNeverOverdue(string dueOn)
    {
        ExpenseOverdue.IsOverdue(PaymentStatus.Paid, Date(dueOn), Date("2026-12-07")).ShouldBeFalse();
        ExpenseOverdue.IsOverdue(PaymentStatus.Paid, null, Date("2026-12-07")).ShouldBeFalse();
        ExpenseOverdue.DaysPastDue(PaymentStatus.Paid, Date(dueOn), Date("2026-12-07")).ShouldBeNull();
    }

    [Fact]
    public void AC5_ToPayWithoutDueDate_IsNotOverdue() =>
        ExpenseOverdue.IsOverdue(PaymentStatus.ToPay, null, Date("2026-12-07")).ShouldBeFalse();
}
