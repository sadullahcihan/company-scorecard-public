using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class UserRepository(ScorecardDbContext context) : IUserRepository
{
    public async Task<User?> FindByEmailForSignInAsync(string email, CancellationToken cancellationToken)
    {
        // T-2 — written reason for IgnoreQueryFilters: sign-in runs before any tenant is known, so the
        // tenant filter (current organization = none) would hide every user. The bypass is limited to
        // this one read: an exact e-mail match (unique index) returning at most one user, whose own
        // organization then goes into the token. Covered by the AC-2 sign-in tests and, for isolation,
        // by the AC-4 tests (a signed-in user only ever sees their own organization's data).
        var user = await context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Byte-exact, case-sensitive even if a database collation ever compared otherwise.
        return user is not null && string.Equals(user.Email, email, StringComparison.Ordinal) ? user : null;
    }

    public async Task<bool> TryReplaceCredentialAsync(
        Guid userId, byte[] expectedHash, PasswordCredential replacement, CancellationToken cancellationToken)
    {
        // T-2 — written reason for IgnoreQueryFilters and ExecuteUpdate: sign-in has no tenant yet, so the tenant
        // filter would hide the user. The bypass writes one row chosen by primary key, only the two credential
        // columns, and only while the stored hash is still the one the caller verified (compare-and-swap).
        // Tenant isolation: PasswordUpgradeTests.PB4_Upgrade_ChangesOnlyOwnCredential_OtherUsersAndOrganizationsByteIdentical.
        var rows = await context.Users
            .IgnoreQueryFilters()
            .Where(u => u.Id == userId && u.PasswordHash == expectedHash)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(u => u.PasswordHash, replacement.Hash)
                    .SetProperty(u => u.PasswordSalt, replacement.Salt),
                cancellationToken);

        return rows == 1;
    }

    public async Task<IReadOnlyList<UserSummary>> GetQuoteResponsiblesAsync(CancellationToken cancellationToken) =>
        await context.Users
            .AsNoTracking()
            .Where(u => u.Role == Role.Owner || u.Role == Role.Sales)
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.Id)
            .Select(u => new UserSummary(u.Id, u.FullName))
            .ToListAsync(cancellationToken);

    public Task<UserSessionState?> GetSessionStateAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new UserSessionState(u.Status, u.AccessVersion, u.PasswordChangeRequired))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users.SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<bool> EmailKeyInUseAsync(string emailKey, CancellationToken cancellationToken) =>
        // T-2 — written reason for IgnoreQueryFilters: an e-mail address is unique across all organizations (spec 0012, requirement 4), so the
        // existence check must see every organization's users. It selects only a bool: no row, no organization, nothing about the holder
        // leaves this method. Cross-organization behavior is covered by UserAdminTests.AC4_EmailTaken_SameOtherOrgDeactivatedCaseVariant_*.
        context.Users.IgnoreQueryFilters().AnyAsync(u => u.EmailKey == emailKey, cancellationToken);

    public Task<int> CountActiveOwnersAsync(CancellationToken cancellationToken) =>
        context.Users.CountAsync(u => u.Role == Role.Owner && u.Status == UserStatus.Active, cancellationToken);

    public void Add(User user) => context.Users.Add(user);

    public void ExpectVersion(User user, int version)
    {
        var entry = context.Entry(user);
        entry.Property(u => u.AccessVersion).OriginalValue = version;

        // Always write the user row, so a stale version is detected even when no value changed.
        entry.Property(u => u.UpdatedAt).IsModified = true;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    public async Task<IReadOnlyList<OrganizationUserRow>> GetOrganizationUsersAsync(CancellationToken cancellationToken) =>
        await context.Users
            .AsNoTracking()
            .OrderBy(u => u.Status == UserStatus.Active ? 0 : 1)
            .ThenBy(u => u.Status != UserStatus.Active ? 0 : u.Role == Role.Owner ? 1 : u.Role == Role.Sales ? 2 : u.Role == Role.Finance ? 3 : 4)
            .ThenBy(u => EF.Functions.Collate(u.FullName, ScorecardDbContext.TurkishCollation))
            .ThenBy(u => u.Id)
            .Select(u => new OrganizationUserRow(u.Id, u.FullName, u.Email, u.Role, u.Status, u.AccessVersion))
            .ToListAsync(cancellationToken);
}
