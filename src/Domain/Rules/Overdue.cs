namespace CompanyScorecard.Domain.Rules;

/// <summary>
/// Requirement 8 on local dates only: an invoice is overdue when something remains and today is after its due date
/// (on the due date itself it is not). Computed on every read, never stored.
/// </summary>
public static class Overdue
{
    public static DateOnly DueDate(DateOnly invoiceDate, int paymentTermDays) => invoiceDate.AddDays(paymentTermDays);

    public static bool IsOverdue(DateOnly dueDate, decimal remaining, DateOnly today) => remaining > 0m && today > dueDate;

    public static int DaysOverdue(DateOnly dueDate, decimal remaining, DateOnly today) =>
        IsOverdue(dueDate, remaining, today) ? today.DayNumber - dueDate.DayNumber : 0;
}
