namespace CompanyScorecard.Application.Features.Scorecard;

/// <summary>
/// The pure parts of the two Karne v2 cards (spec 0015): the result, the age of the oldest overdue invoice and the
/// note each card carries. The sums and counts themselves are SQL aggregates (T-3); the page never computes any of this.
/// </summary>
public static class KarneV2Figures
{
    public const string NoteNegative = "NEGATIVE";
    public const string NoteNoMovement = "NO_MOVEMENT";
    public const string NoteNoExpenseYet = "NO_EXPENSE_YET";

    public const string NoteNoneOverdue = "NONE_OVERDUE";
    public const string NoteNoInvoiceYet = "NO_INVOICE_YET";

    public const string ScopeOrganization = "ORGANIZATION";
    public const string ScopeOwnJobs = "OWN_JOBS";

    /// <summary>Result = Tahsil edilen − Ödenen gider, an exact decimal difference (requirement 1).</summary>
    public static decimal Result(decimal collected, decimal paid) => collected - paid;

    /// <summary>
    /// The one line of the Gelir − gider card. "No expense at all" wins over "no movement" (plan 0015 R1: it also
    /// explains the three zeros), then "no movement in the period", then a negative result; otherwise no note.
    /// Movement means a counted collection or a counted paid expense, not a non-zero amount.
    /// </summary>
    public static string? CashFlowNote(bool anyExpenseEver, int collectedCount, int paidCount, decimal result)
    {
        if (!anyExpenseEver)
        {
            return NoteNoExpenseYet;
        }

        if (collectedCount == 0 && paidCount == 0)
        {
            return NoteNoMovement;
        }

        return result < 0m ? NoteNegative : null;
    }

    /// <summary>The line of the Geciken tahsilat card: none while an invoice is overdue; otherwise told apart by whether any invoice exists in the caller's scope (plan 0015 R2: a cancelled invoice counts).</summary>
    public static string? OverdueNote(int overdueInvoiceCount, bool anyInvoice)
    {
        if (overdueInvoiceCount > 0)
        {
            return null;
        }

        return anyInvoice ? NoteNoneOverdue : NoteNoInvoiceYet;
    }

    /// <summary>Whole local days from the oldest overdue due date to today; null when nothing is overdue.</summary>
    public static int? OldestDays(DateOnly today, DateOnly? oldestDue) =>
        oldestDue is { } due ? today.DayNumber - due.DayNumber : null;
}
