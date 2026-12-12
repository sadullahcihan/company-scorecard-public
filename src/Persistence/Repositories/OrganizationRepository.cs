using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class OrganizationRepository(ScorecardDbContext context) : IOrganizationRepository
{
    public Task<Organization?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Organizations.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        context.Organizations.SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    public void ExpectVersion(Organization organization, uint version)
    {
        var entry = context.Entry(organization);
        entry.Property(o => o.Version).OriginalValue = version;

        // Always write the organization row, so a stale version is detected even when no value changed.
        entry.Property(o => o.UpdatedAt).IsModified = true;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
