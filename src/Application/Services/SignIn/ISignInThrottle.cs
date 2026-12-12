namespace CompanyScorecard.Application.Services.SignIn;

/// <summary>A reserved attempt: counted as a failure from the moment it is reserved until it is resolved as a success.</summary>
public sealed record SignInReservation(byte[] KeyHash, DateTimeOffset At);

/// <summary>What recording a failure did to the address key.</summary>
public enum SignInFailureOutcome
{
    /// <summary>Counted; below the threshold — the caller answers with its usual failure.</summary>
    Counted = 0,

    /// <summary>This failure was the fifth: the key is locked from now on (one warning log line).</summary>
    LockedNow = 1,

    /// <summary>The key was already locked by a parallel attempt.</summary>
    AlreadyLocked = 2,
}

/// <summary>
/// The per-address-key lock of spec 0017 (requirements 9–11, plan R1): 5 failed attempts within 15 minutes lock the key for 15 minutes
/// from the fifth. Reserve before verify: a password is verified only under a reservation, so at most 5 verifications happen before the
/// lock however many attempts arrive at once, and none during the lock. Writes commit on their own, outside any request transaction.
/// </summary>
public interface ISignInThrottle
{
    /// <summary>Null when the key is locked (or the reservation could not be stored): verify nothing, answer with the lock.</summary>
    Task<SignInReservation?> ReserveAsync(string email, CancellationToken cancellationToken);

    /// <summary>The reserved attempt failed (unknown address, deactivated account, wrong password alike).</summary>
    Task<SignInFailureOutcome> RecordFailureAsync(SignInReservation reservation, CancellationToken cancellationToken);

    /// <summary>The reserved attempt succeeded: the count starts again at zero (a running lock is never lifted).</summary>
    Task ResetAsync(SignInReservation reservation, CancellationToken cancellationToken);

    /// <summary>
    /// Spec 0019, D2: deletes the address's row — the count and a running lock both go (unlike <see cref="ResetAsync"/>, which never lifts a lock).
    /// Called by an Owner's password reset after its commit.
    /// </summary>
    Task ClearAsync(string email, CancellationToken cancellationToken);

    /// <summary>
    /// The reserved attempt is withdrawn uncounted (review R-2): the password was right but the request failed afterwards (a conflicting
    /// change, a database error). Only this attempt is removed; other counted failures and a running lock stay.
    /// </summary>
    Task ReleaseAsync(SignInReservation reservation, CancellationToken cancellationToken);
}
