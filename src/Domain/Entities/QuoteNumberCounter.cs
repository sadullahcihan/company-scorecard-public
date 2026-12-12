using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// The last quote number given in one organization and year (BR-1). Advanced only by an atomic upsert
/// inside the creating transaction; its row lock serializes concurrent creates.
/// </summary>
public class QuoteNumberCounter : ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public int Year { get; set; }

    public int LastNumber { get; set; }
}
