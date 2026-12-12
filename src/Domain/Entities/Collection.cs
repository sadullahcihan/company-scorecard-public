using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>Money received against an invoice, possibly part of it. Never edited or deleted; cancelled once like an invoice.</summary>
public class Collection : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public Guid JobId { get; set; }

    public Guid InvoiceId { get; set; }

    public DateOnly CollectionDate { get; set; }

    public decimal Amount { get; set; }

    public string? Note { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public Guid? CancelledByUserId { get; set; }

    public string? CancelReason { get; set; }
}
