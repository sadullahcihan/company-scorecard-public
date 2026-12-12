using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>Append-only record of a state transition or revision (BR-14); never updated or deleted.</summary>
public class EventLog : Entity, ITenantOwned, IAppendOnly
{
    public Guid OrganizationId { get; set; }

    /// <summary>The kind of entity the entry is about, e.g. "Quote".</summary>
    public string EntityType { get; set; } = string.Empty;

    public Guid EntityId { get; set; }

    /// <summary>What happened, e.g. a <see cref="Enums.QuoteEventType"/> name.</summary>
    public string Event { get; set; } = string.Empty;

    /// <summary>The user who acted; null = "Sistem" (the migration backfill only).</summary>
    public Guid? ActorUserId { get; set; }

    /// <summary>Short context such as the quote number and revision; never personal data.</summary>
    public string? Detail { get; set; }

    /// <summary>
    /// Structured old and new values as JSON (<c>jsonb</c>), for entries that keep more than the short <see cref="Detail"/>:
    /// the expense entries of spec 0010 (<c>{"old":…,"new":…,"pastPeriodEdit":bool}</c>). Null for every other entry.
    /// </summary>
    public string? Payload { get; set; }
}
