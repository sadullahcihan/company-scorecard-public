namespace CompanyScorecard.Domain.Entities;

/// <summary>
/// The failed-attempt count and lock of one address key (spec 0017, requirements 9–11, plan R1). Not tenant-owned: it exists before
/// any organization is known and for addresses that belong to no user. The key is the SHA-256 of the address key, so a typed address
/// is never stored (KVKK). One row per key; every write checks <see cref="Version"/>, so parallel attempts cannot both pass.
/// </summary>
public class SignInThrottle
{
    /// <summary>SHA-256 of the <c>email_key</c> (32 bytes).</summary>
    public byte[] KeyHash { get; set; } = [];

    /// <summary>The times of the failed (or reserved, not yet resolved) attempts of the last 15 minutes, oldest first.</summary>
    public List<DateTimeOffset> Failures { get; set; } = [];

    /// <summary>While in the future, no password is verified for this key.</summary>
    public DateTimeOffset? LockedUntil { get; set; }

    /// <summary>The last write; idle rows are swept by it.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Optimistic-concurrency token (PostgreSQL <c>xmin</c>).</summary>
    public uint Version { get; set; }
}
