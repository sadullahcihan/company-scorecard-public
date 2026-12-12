using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>
/// Overdue is computed, never stored (spec 0010, requirement 4): a to-pay expense whose due date is before
/// "today" in the organization's zone. On its due date it is not yet overdue; a paid expense never is.
/// The same predicate is written in SQL for the list filter and the totals; this is the reference.
/// </summary>
public static class ExpenseOverdue
{
    public static bool IsOverdue(PaymentStatus status, DateOnly? dueOn, DateOnly today) =>
        status == PaymentStatus.ToPay && dueOn is { } due && due < today;

    /// <summary>Whole days past the due date; null when the expense is not overdue.</summary>
    public static int? DaysPastDue(PaymentStatus status, DateOnly? dueOn, DateOnly today) =>
        IsOverdue(status, dueOn, today) ? today.DayNumber - dueOn!.Value.DayNumber : null;
}
