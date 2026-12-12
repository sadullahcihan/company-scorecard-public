namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>
/// The past-period flag of an audit entry (spec 0010, requirement 10; BR-14, BR-19): true when the month of the
/// old or the new expense date is before the current month in the organization's zone. A back-dated create is
/// flagged too (it changes a closed month); a delete has no new date, a create no old one.
/// </summary>
public static class PastPeriod
{
    public static bool IsPastPeriodEdit(DateOnly? oldExpenseDate, DateOnly? newExpenseDate, DateOnly today) =>
        IsBeforeMonthOf(oldExpenseDate, today) || IsBeforeMonthOf(newExpenseDate, today);

    private static bool IsBeforeMonthOf(DateOnly? date, DateOnly today) =>
        date is { } value && (value.Year < today.Year || (value.Year == today.Year && value.Month < today.Month));
}
