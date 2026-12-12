using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

public interface IOrganizationRepository
{
    Task<Organization?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The organization as a tracked entity, for a profile save.</summary>
    Task<Organization?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Makes the save conditional on the version the caller read (xmin); the row is always written, so a stale version is detected even when no value changed.</summary>
    void ExpectVersion(Organization organization, uint version);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
