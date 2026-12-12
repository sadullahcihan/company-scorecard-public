using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>R0, R1, … of a quote (BR-3). Append-only: never updated or deleted.</summary>
public class QuoteRevision : Entity, ITenantOwned, IAppendOnly
{
    public Guid OrganizationId { get; set; }

    public Guid QuoteId { get; set; }

    public int Number { get; set; }

    public decimal Amount { get; set; }

    public DateOnly ValidUntil { get; set; }

    public string? ScopeNote { get; set; }

    /// <summary>Required for R1 and later; null for R0.</summary>
    public string? ChangeNote { get; set; }

    public Guid CreatedByUserId { get; set; }
}
