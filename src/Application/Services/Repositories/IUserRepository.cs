using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>A user as a pick-list entry (no credentials).</summary>
public sealed record UserSummary(Guid Id, string FullName);

/// <summary>A user as the Ayarlar list shows them: no hash, salt, token or e-mail key.</summary>
public sealed record OrganizationUserRow(Guid Id, string FullName, string Email, Role Role, UserStatus Status, int AccessVersion);

/// <summary>What a request's session check needs from the user row: status, access version and the forced-change flag (spec 0017), nothing else.</summary>
public sealed record UserSessionState(UserStatus Status, int AccessVersion, bool PasswordChangeRequired = false);

public interface IUserRepository
{
    /// <summary>
    /// Sign-in lookup by e-mail, matched exactly (case-sensitive, byte-exact). The only query on
    /// tenant data that runs before a tenant is known, so it bypasses the tenant filter (T-2);
    /// it returns at most the one user whose e-mail matches.
    /// </summary>
    Task<User?> FindByEmailForSignInAsync(string email, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the signing-in user's credential (hash and salt together, one statement) only while the stored
    /// hash still equals <paramref name="expectedHash"/> — a parallel sign-in or a password change that got there
    /// first is never overwritten. Returns false when no row matched (not an error). Spec 0013, CB-3/CB-4.
    /// </summary>
    Task<bool> TryReplaceCredentialAsync(Guid userId, byte[] expectedHash, PasswordCredential replacement, CancellationToken cancellationToken);

    /// <summary>
    /// The status and access version of a user of the current organization (tenant filter applies; a user of another organization is null).
    /// One primary-key read of three columns, untracked: it runs on every authenticated request (spec 0012, plan R2).
    /// </summary>
    Task<UserSessionState?> GetSessionStateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>A user of the current organization (tenant filter applies).</summary>
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Owner and Sales users of the current organization by name â€” who can be responsible for a quote.</summary>
    Task<IReadOnlyList<UserSummary>> GetQuoteResponsiblesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// A user of the current organization as a tracked entity, for a role or status change (tenant filter applies: a user of another
    /// organization is null, the same as an unknown id).
    /// </summary>
    Task<User?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Whether any account in any organization has this e-mail key. T-2 reason for bypassing the tenant filter: an address is unique across
    /// organizations (spec 0012, requirement 4), so the check must see every organization; it returns only a bool, never a row or an organization.
    /// </summary>
    Task<bool> EmailKeyInUseAsync(string emailKey, CancellationToken cancellationToken);

    /// <summary>Active users with the Owner role in the current organization (tenant filter applies), read at the moment of the call.</summary>
    Task<int> CountActiveOwnersAsync(CancellationToken cancellationToken);

    void Add(User user);

    /// <summary>Makes the save conditional on the access version the caller read; the row is always written, so a stale version is detected even when nothing else changed.</summary>
    void ExpectVersion(User user, int version);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Every user of the current organization (tenant filter applies): active users by role rank, then name in Turkish collation, then id;
    /// deactivated users after them by name, then id. Credentials are never read.
    /// </summary>
    Task<IReadOnlyList<OrganizationUserRow>> GetOrganizationUsersAsync(CancellationToken cancellationToken);
}
