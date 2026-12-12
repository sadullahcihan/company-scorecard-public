using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// A tracked number, date and amount on a plan item (not an accounting document). The row is never edited or
/// deleted; a mistake is cancelled once (cancelled_at, by, reason) and excluded from every sum.
/// </summary>
public class Invoice : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public Guid JobId { get; set; }

    public Guid PlanItemId { get; set; }

    /// <summary>Trimmed; unique per organization ignoring Turkish letter case, also after cancellation.</summary>
    public string Number { get; set; } = string.Empty;

    public DateOnly InvoiceDate { get; set; }

    /// <summary>Equals the plan item's amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>The job's term when the invoice was recorded.</summary>
    public int PaymentTermDays { get; set; }

    /// <summary>Invoice date plus <see cref="PaymentTermDays"/>, stored (a check enforces it).</summary>
    public DateOnly DueDate { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public Guid? CancelledByUserId { get; set; }

    public string? CancelReason { get; set; }
}
