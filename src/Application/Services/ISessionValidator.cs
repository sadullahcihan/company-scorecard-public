namespace CompanyScorecard.Application.Services;

/// <summary>What the per-request session check found.</summary>
public enum SessionCheck
{
    /// <summary>The token no longer matches the user's row (unknown, other organization, deactivated, other access version) → 401.</summary>
    Ended = 0,

    /// <summary>The session holds the role's normal rights.</summary>
    Current = 1,

    /// <summary>A current session of a user who must still replace the initial password (spec 0017, requirement 6).</summary>
    PasswordChangeRequired = 2,
}

/// <summary>
/// Checks the caller's token against the user's current row on every authenticated request (spec 0012, requirement 8):
/// the user exists in the token's organization, is active, and has the access version the token was issued with.
/// </summary>
public interface ISessionValidator
{
    /// <summary>The session's state from one read of the user row (spec 0017 adds the forced-change flag to the same read).</summary>
    Task<SessionCheck> CheckAsync(CancellationToken cancellationToken);

    /// <summary>True unless the session has ended; a restricted session is current.</summary>
    Task<bool> IsSessionCurrentAsync(CancellationToken cancellationToken);
}
