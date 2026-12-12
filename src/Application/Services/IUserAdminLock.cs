namespace CompanyScorecard.Application.Services;

/// <summary>
/// Serializes the user changes of one organization (spec 0012, plan R4): taken first inside a write request's transaction, held to its end.
/// The second of two parallel changes then reads the first's committed result, so "at least one active Owner" holds under concurrency.
/// </summary>
public interface IUserAdminLock
{
    Task AcquireAsync(Guid organizationId, CancellationToken cancellationToken);
}
