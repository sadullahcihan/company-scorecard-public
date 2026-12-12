using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;

namespace CompanyScorecard.Persistence.Seeding.DemoTopUps;

/// <summary>A demo organization with the people and customers a top-up writes quotes for.</summary>
/// <param name="Organization">The tenant.</param>
/// <param name="Owner">Closes every closed demo quote.</param>
/// <param name="Sales">Responsible for every second demo quote.</param>
/// <param name="Customers">The organization's customers in title order; never empty.</param>
public sealed record DemoOrganization(Organization Organization, User Owner, User Sales, IReadOnlyList<Customer> Customers);

/// <summary>
/// One later spec's extension of the Development demo data (spec 0008, T1-3). Every implementation in this
/// assembly is found by <see cref="DemoTopUpRunner"/> (no list to edit) and runs once per organization:
/// its <see cref="Key"/> is recorded as a marker, so a second run adds nothing. A top-up only adds rows —
/// it never changes or deletes an existing one — and runs in Development only.
/// </summary>
public interface IDemoDataTopUp
{
    /// <summary>The marker key, unique and stable, e.g. <c>karne-v1</c>.</summary>
    string Key { get; }

    /// <summary>Adds the missing demo set of <paramref name="organization"/>; the runner saves and records the marker in one transaction.</summary>
    Task ApplyAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken);
}
