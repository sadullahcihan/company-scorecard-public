using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// The target of one month: whole liras from 0 to 999.999.999 (database check). A month without a target has no row; a ₺0 target
/// is a row. Clearing a target deletes the row (the change stays in the event log).
/// </summary>
public class Target : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public Guid TargetYearId { get; set; }

    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; set; }

    public decimal Amount { get; set; }
}
