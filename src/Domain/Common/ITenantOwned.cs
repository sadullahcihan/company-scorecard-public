namespace CompanyScorecard.Domain.Common;

/// <summary>
/// A record that belongs to exactly one organization. Persistence filters every query on it to the
/// current organization and stamps <see cref="OrganizationId"/> on insert (docs/architecture.md, Multi-tenancy).
/// </summary>
public interface ITenantOwned
{
    Guid OrganizationId { get; set; }
}
