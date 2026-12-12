using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// The last job number given in one organization. Advanced only by an atomic upsert inside the closing transaction;
/// its row lock serializes concurrent wins.
/// </summary>
public class JobNumberCounter : ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public int LastNumber { get; set; }
}
