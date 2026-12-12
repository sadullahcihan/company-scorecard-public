using CompanyScorecard.Application.Services.Repositories;
using ThrottleRow = CompanyScorecard.Domain.Entities.SignInThrottle;

namespace CompanyScorecard.Application.Services.SignIn;

/// <summary>
/// One row per address key (plan R1). Reserve: drop failures older than the window, refuse while locked or while 5 attempts are counted
/// (recorded or still in flight), else append this attempt and save at the read version — a parallel write makes the save fail and the
/// whole step is repeated. Every decision uses the app clock (<see cref="TimeProvider"/>), so tests drive it with a fake one.
/// </summary>
public sealed class SignInThrottle(ISignInThrottleRepository repository, TimeProvider timeProvider) : ISignInThrottle
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    // A conflict means another attempt for the same key wrote first; after this many the attempt fails closed (lock response).
    private const int MaxRetries = 20;
    private const int SweepLimit = 50;

    public async Task<SignInReservation?> ReserveAsync(string email, CancellationToken cancellationToken)
    {
        var key = SignInKey.Of(email);
        for (var attempt = 0; attempt < MaxRetries; attempt++)
        {
            var now = Now();
            var stored = await repository.FindAsync(key, cancellationToken);
            var row = stored ?? new ThrottleRow { KeyHash = key };
            if (row.LockedUntil > now)
            {
                return null;
            }

            if (row.LockedUntil is not null)
            {
                // The lock has ended: the count starts at zero (requirement 9).
                row.LockedUntil = null;
                row.Failures.Clear();
            }

            Prune(row, now);
            if (row.Failures.Count >= MaxFailures)
            {
                return null;
            }

            row.Failures.Add(now);
            row.UpdatedAt = now;
            if (await repository.TrySaveAsync(row, stored is null, cancellationToken))
            {
                if (stored is null)
                {
                    await repository.SweepAsync(now - Window, now, SweepLimit, cancellationToken);
                }

                return new SignInReservation(key, now);
            }
        }

        return null;
    }

    public async Task<SignInFailureOutcome> RecordFailureAsync(SignInReservation reservation, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxRetries; attempt++)
        {
            var now = Now();
            var stored = await repository.FindAsync(reservation.KeyHash, cancellationToken);
            var row = stored ?? new ThrottleRow { KeyHash = reservation.KeyHash };
            if (row.LockedUntil > now)
            {
                return SignInFailureOutcome.AlreadyLocked;
            }

            if (row.LockedUntil is not null)
            {
                row.LockedUntil = null;
                row.Failures.Clear();
            }

            // A parallel success may have cleared the row after this attempt was reserved: the failure still counts.
            if (!row.Failures.Contains(reservation.At))
            {
                row.Failures.Add(reservation.At);
                row.Failures.Sort();
            }

            Prune(row, now);
            var locks = row.Failures.Count >= MaxFailures;
            if (locks)
            {
                row.LockedUntil = now + LockDuration;
                row.Failures.Clear();
            }

            row.UpdatedAt = now;
            if (await repository.TrySaveAsync(row, stored is null, cancellationToken))
            {
                return locks ? SignInFailureOutcome.LockedNow : SignInFailureOutcome.Counted;
            }
        }

        // The failure was already counted when it was reserved.
        return SignInFailureOutcome.Counted;
    }

    public async Task ResetAsync(SignInReservation reservation, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxRetries; attempt++)
        {
            var stored = await repository.FindAsync(reservation.KeyHash, cancellationToken);
            if (stored is null || stored.LockedUntil > Now())
            {
                return;
            }

            if (await repository.TryDeleteAsync(stored, cancellationToken))
            {
                return;
            }
        }
    }

    public async Task ClearAsync(string email, CancellationToken cancellationToken)
    {
        var key = SignInKey.Of(email);
        for (var attempt = 0; attempt < MaxRetries; attempt++)
        {
            var stored = await repository.FindAsync(key, cancellationToken);
            if (stored is null || await repository.TryDeleteAsync(stored, cancellationToken))
            {
                return;
            }
        }
    }

    public async Task ReleaseAsync(SignInReservation reservation, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxRetries; attempt++)
        {
            var stored = await repository.FindAsync(reservation.KeyHash, cancellationToken);
            if (stored is null || stored.LockedUntil > Now() || !stored.Failures.Remove(reservation.At))
            {
                // Nothing of this attempt is left to withdraw (a parallel success cleared it), or a lock runs: it is never lifted.
                return;
            }

            stored.UpdatedAt = Now();
            if (await repository.TrySaveAsync(stored, isNew: false, cancellationToken))
            {
                return;
            }
        }
    }

    // Review R-1: the clock has 100 ns ticks, PostgreSQL timestamptz keeps microseconds. Every time this class stores or compares is
    // truncated to the microsecond first, so a reservation read back from the row still equals the reservation the caller holds (else a
    // failure would be counted twice and the key would lock after three).
    private DateTimeOffset Now()
    {
        var now = timeProvider.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private static void Prune(ThrottleRow row, DateTimeOffset now)
    {
        var oldest = now - Window;
        row.Failures.RemoveAll(time => time <= oldest);
    }
}
