using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace CompanyScorecard.WebAPI.Security;

/// <summary>
/// PBKDF2-HMAC-SHA512 in the ASP.NET Core Identity V3 format (spec 0013). The hash column holds the raw V3
/// bytes and the salt column stays empty. Identity's V3 hashing is fixed to HMACSHA512, a 128-bit salt and a
/// 256-bit key; only the iteration count is configured, from <see cref="PasswordHashing.CurrentIterationCount"/>.
/// Identity compares the derived key in fixed time and reports a lower stored cost as "rehash needed".
/// </summary>
public sealed class IdentityPasswordCredentialHasher : IPasswordCredentialHasher
{
    // PasswordHasher<TUser> never reads the user; one shared instance keeps the call honest and cheap.
    private static readonly User _unusedUser = new();

    private readonly PasswordHasher<User> _hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = PasswordHashing.CurrentIterationCount,
    }));

    private int _createCount;

    // Made eagerly (not on the first unknown-e-mail sign-in), so that request never pays an extra hash (CB-5).
    public IdentityPasswordCredentialHasher()
    {
        Dummy = Create(Guid.NewGuid().ToString("N"));
    }

    public PasswordCredential Dummy { get; }

    /// <summary>How many credentials this instance has created; a test seam for the eager dummy.</summary>
    public int CreateCount => Volatile.Read(ref _createCount);

    public PasswordCredential Create(string password)
    {
        Interlocked.Increment(ref _createCount);
        return new(Convert.FromBase64String(_hasher.HashPassword(_unusedUser, password)), []);
    }

    public PasswordCheck Verify(PasswordCredential stored, string password)
    {
        var info = PasswordCredentialFormat.Describe(stored);
        return info.Kind switch
        {
            PasswordCredentialKind.IdentityV3 => VerifyIdentityV3(stored, info, password),

            // Spec 0017, requirement 13: anything else — the removed legacy format included — fails and is never upgraded.
            _ => PasswordCheck.Failed,
        };
    }

    private PasswordCheck VerifyIdentityV3(PasswordCredential stored, PasswordCredentialInfo info, string password)
    {
        // Only Base64 made from stored bytes is ever handed to Identity (its decoder throws on malformed text),
        // and only a PRF Identity knows (0 = SHA1, 1 = SHA256, 2 = SHA512).
        if (info.Prf is < 0 or > PasswordHashing.HmacSha512PrfId)
        {
            return PasswordCheck.Failed;
        }

        var result = _hasher.VerifyHashedPassword(_unusedUser, Convert.ToBase64String(stored.Hash), password);
        return result switch
        {
            PasswordVerificationResult.Success => PasswordCheck.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessUpgradeNeeded,
            _ => PasswordCheck.Failed,
        };
    }
}
