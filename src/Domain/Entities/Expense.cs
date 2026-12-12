using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// One recorded cost (spec 0010): a fact about money spent or still to be paid, edited in place (every change is in the
/// event log) and really deleted (its values stay in the log). Linked to a job it is that job's cost, otherwise general overhead.
/// Overdue is computed from <see cref="DueOn"/> and today, never stored.
/// </summary>
public class Expense : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public DateOnly ExpenseDate { get; set; }

    /// <summary>TRY excluding VAT, greater than zero, at most 999.999.999,99, two decimals.</summary>
    public decimal Amount { get; set; }

    public Guid CategoryId { get; set; }

    public string? Supplier { get; set; }

    public string? Note { get; set; }

    /// <summary>The job this expense is a cost of; null = general (genel gider).</summary>
    public Guid? JobId { get; set; }

    public PaymentStatus PaymentStatus { get; set; }

    /// <summary>Set exactly when <see cref="PaymentStatus"/> is <see cref="PaymentStatus.Paid"/> (database check).</summary>
    public DateOnly? PaidOn { get; set; }

    /// <summary>Set exactly when <see cref="PaymentStatus"/> is <see cref="PaymentStatus.ToPay"/> (database check).</summary>
    public DateOnly? DueOn { get; set; }

    public Guid CreatedByUserId { get; set; }

    /// <summary>Optimistic-concurrency token (PostgreSQL <c>xmin</c>); every write carries the version it read.</summary>
    public uint Version { get; set; }
}
