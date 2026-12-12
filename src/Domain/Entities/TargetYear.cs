using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// The header of one organization's targets for one calendar year and metric (spec 0016, plan R2). Its xmin <see cref="Version"/>
/// is the conflict version of the whole year: every save that changes something touches the header, so a stale form is refused.
/// </summary>
public class TargetYear : Entity, ITenantOwned
{
    public Guid OrganizationId { get; set; }

    public int Year { get; set; }

    public TargetMetric Metric { get; set; }

    /// <summary>Optimistic-concurrency token (PostgreSQL <c>xmin</c>).</summary>
    public uint Version { get; set; }
}
