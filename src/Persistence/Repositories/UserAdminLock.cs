using CompanyScorecard.Application.Services;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

/// <summary>A transaction-scoped PostgreSQL advisory lock per organization; it is released by the commit or rollback of the request's transaction.</summary>
public class UserAdminLock(ScorecardDbContext context) : IUserAdminLock
{
    public async Task AcquireAsync(Guid organizationId, CancellationToken cancellationToken) =>
        // Raw SQL reason: pg_advisory_xact_lock has no table behind it, so LINQ cannot express it. The key is the organization id (a Guid,
        // never user input) hashed to the 64-bit lock key; no table data is read or written.
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({organizationId.ToString()}, 0))", cancellationToken);
}
