using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// A spending category of one organization (spec 0010 requirement 7). The six defaults are inserted by the database
/// (function <c>seed_default_expense_categories</c> and the trigger on <c>organizations</c>), so no creation path can forget them.
/// </summary>
public class ExpenseCategory : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    /// <summary>1–40 characters, unique within the organization ignoring Turkish letter case.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optimistic-concurrency token (PostgreSQL <c>xmin</c>); a rename or delete carries the version it read.</summary>
    public uint Version { get; set; }
}
