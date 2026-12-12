using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// An offer to a customer. While DRAFT its terms live on this row (edits overwrite them, shown as R0);
/// R0 is written to <see cref="QuoteRevision"/> once, when the quote first leaves DRAFT. After that the
/// row mirrors the latest revision (amount, validity, scope).
/// </summary>
public class Quote : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    /// <summary><c>TKF-YYYY-NNN</c> (BR-1), unique per organization.</summary>
    public string Number { get; set; } = string.Empty;

    /// <summary>The numbering year: the creation date's year in the organization's time zone.</summary>
    public int Year { get; set; }

    public Guid CustomerId { get; set; }

    /// <summary>The creator; not changeable in spec 0006.</summary>
    public Guid ResponsibleUserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public QuoteStatus Status { get; set; } = QuoteStatus.Draft;

    /// <summary>The current revision's amount (excluding VAT, organization currency).</summary>
    public decimal Amount { get; set; }

    public DateOnly ValidUntil { get; set; }

    public string? ScopeNote { get; set; }

    /// <summary>Number of the latest revision (0 = R0).</summary>
    public int CurrentRevision { get; set; }

    /// <summary>First sending; the age starts here (a draft: at creation).</summary>
    public DateTimeOffset? SentAt { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public Guid? ClosedByUserId { get; set; }

    public LostReason? LostReason { get; set; }

    public string? LostNote { get; set; }

    /// <summary>Set when won: the current revision's amount (BR-5).</summary>
    public decimal? ContractAmount { get; set; }

    public DateTimeOffset LastChangedAt { get; set; }

    /// <summary>Optimistic-concurrency token (PostgreSQL <c>xmin</c>); every write carries the version it read.</summary>
    public uint Version { get; set; }
}
