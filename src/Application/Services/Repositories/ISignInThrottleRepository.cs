using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>
/// The <c>sign_in_throttles</c> rows (spec 0017, plan R1). Every call runs on its own connection outside any ambient transaction, so a
/// counted failure survives a request that rolls back (a refused password change). Writes are conditional on the row version read.
/// </summary>
public interface ISignInThrottleRepository
{
    /// <summary>The row of a key as stored now (untracked, with its version), or null.</summary>
    Task<SignInThrottle?> FindAsync(byte[] keyHash, CancellationToken cancellationToken);

    /// <summary>Inserts (<paramref name="isNew"/>) or updates the row at the version it was read with. False when another write got there first.</summary>
    Task<bool> TrySaveAsync(SignInThrottle row, bool isNew, CancellationToken cancellationToken);

    /// <summary>Deletes the row at the version it was read with. False when another write got there first.</summary>
    Task<bool> TryDeleteAsync(SignInThrottle row, CancellationToken cancellationToken);

    /// <summary>Deletes at most <paramref name="limit"/> rows not written since <paramref name="idleSince"/> and not locked at <paramref name="now"/>.</summary>
    Task SweepAsync(DateTimeOffset idleSince, DateTimeOffset now, int limit, CancellationToken cancellationToken);
}
