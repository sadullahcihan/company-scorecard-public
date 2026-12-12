using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

public class Customer : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    /// <summary>The customer's name (API field <c>title</c>, UI "Unvan"); unique per organization ignoring Turkish letter case.</summary>
    public string Title { get; set; } = string.Empty;

    public string? Contact { get; set; }

    public List<string> Tags { get; set; } = [];
}
