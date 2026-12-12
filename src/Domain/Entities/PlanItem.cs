using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Entities;

/// <summary>A taksit or hakediş of a job's revenue plan; the plan is saved as a whole and sums to the contract amount.</summary>
public class PlanItem : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public Guid JobId { get; set; }

    /// <summary>Order of entry; the plan is shown by expected date, then by position.</summary>
    public int Position { get; set; }

    public string Name { get; set; } = string.Empty;

    public PlanItemType Type { get; set; }

    public DateOnly ExpectedDate { get; set; }

    public decimal Amount { get; set; }
}
