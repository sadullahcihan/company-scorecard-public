using System.Transactions;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

/// <summary>
/// Each call uses its own short-lived context, opened with the ambient transaction suppressed: a failed attempt counted during a password
/// change must stay counted when that request's transaction rolls back (spec 0017, requirement 4).
/// </summary>
public sealed class SignInThrottleRepository(DbContextOptions<ScorecardDbContext> options, ICurrentUser currentUser, TimeProvider timeProvider)
    : ISignInThrottleRepository
{
    public Task<SignInThrottle?> FindAsync(byte[] keyHash, CancellationToken cancellationToken) =>
        RunAsync(context => context.SignInThrottles.AsNoTracking().SingleOrDefaultAsync(t => t.KeyHash == keyHash, cancellationToken));

    public Task<bool> TrySaveAsync(SignInThrottle row, bool isNew, CancellationToken cancellationToken) =>
        RunAsync(async context =>
        {
            if (isNew)
            {
                context.SignInThrottles.Add(row);
            }
            else
            {
                // Attached at the version it was read with; the UPDATE matches only that version (xmin).
                context.SignInThrottles.Update(row);
            }

            return await TrySaveChangesAsync(context, cancellationToken);
        });

    public Task<bool> TryDeleteAsync(SignInThrottle row, CancellationToken cancellationToken) =>
        RunAsync(async context =>
        {
            context.SignInThrottles.Remove(row);
            return await TrySaveChangesAsync(context, cancellationToken);
        });

    public Task SweepAsync(DateTimeOffset idleSince, DateTimeOffset now, int limit, CancellationToken cancellationToken) =>
        RunAsync(context =>
            // T-2 — written reason for ExecuteDelete: sign_in_throttles is not tenant-owned (no tenant filter to bypass); the delete is
            // bounded, and touches only rows whose every failure has aged out and whose lock has ended, so no count or lock is lost.
            context.SignInThrottles
                .Where(t => t.UpdatedAt < idleSince && (t.LockedUntil == null || t.LockedUntil <= now))
                .OrderBy(t => t.UpdatedAt)
                .Take(limit)
                .ExecuteDeleteAsync(cancellationToken));

    private static async Task<bool> TrySaveChangesAsync(ScorecardDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (ConcurrencyConflictException)
        {
            // Another attempt for the same key updated or deleted the row first.
            return false;
        }
        catch (DbUpdateException)
        {
            // Another attempt for the same key inserted the row first (primary key).
            return false;
        }
    }

    private async Task<T> RunAsync<T>(Func<ScorecardDbContext, Task<T>> work)
    {
        using var suppress = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
        await using var context = new ScorecardDbContext(options, currentUser, timeProvider);
        return await work(context);
    }
}
