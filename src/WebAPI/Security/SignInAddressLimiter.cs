using System.Collections.Concurrent;

namespace CompanyScorecard.WebAPI.Security;

/// <summary>
/// At most <see cref="PermitLimit"/> sign-in requests per client address in any <see cref="Window"/> (spec 0017, requirement 12). A small
/// sliding window in memory, judged by the app clock (<see cref="TimeProvider"/>) so tests drive it with the fake clock — ASP.NET Core's
/// RateLimiter windows run on real time (plan R5). A restart resets the windows; only the address-key lock must survive one.
/// </summary>
public sealed class SignInAddressLimiter(TimeProvider timeProvider)
{
    public const int PermitLimit = 20;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    // Above this many tracked addresses, idle ones are dropped so a scan of many addresses cannot grow the table without bound.
    private const int SweepThreshold = 10_000;

    private readonly ConcurrentDictionary<string, AddressWindow> _windows = new(StringComparer.Ordinal);

    // Review R-5: the UTC ticks before which no sweep (nor its size check) runs — at most one per window period, never one per request.
    private long _nextSweepTicks;
    private int _sweeps;

    /// <summary>Addresses tracked now (diagnostics and tests).</summary>
    public int TrackedAddresses => _windows.Count;

    /// <summary>Sweeps run so far (diagnostics and tests).</summary>
    public int Sweeps => Volatile.Read(ref _sweeps);

    /// <summary>True when the request may go on (and is counted); false when the address has used its permits in the last minute.</summary>
    public bool TryAcquire(string address)
    {
        var now = timeProvider.GetUtcNow();
        TrySweep(now);

        while (true)
        {
            var window = _windows.GetOrAdd(address, _ => new AddressWindow());
            lock (window)
            {
                if (window.Removed)
                {
                    // A sweep dropped this entry after it was looked up: count on the entry that replaces it, so no request is lost.
                    continue;
                }

                while (window.Times.Count > 0 && window.Times.Peek() <= now - Window)
                {
                    window.Times.Dequeue();
                }

                if (window.Times.Count >= PermitLimit)
                {
                    return false;
                }

                window.Times.Enqueue(now);
                window.LastAt = now;
                return true;
            }
        }
    }

    private void TrySweep(DateTimeOffset now)
    {
        var due = Interlocked.Read(ref _nextSweepTicks);
        if (now.UtcTicks < due || Interlocked.CompareExchange(ref _nextSweepTicks, (now + Window).UtcTicks, due) != due)
        {
            // Not due yet, or another request has just claimed this sweep.
            return;
        }

        // Counted only here, once per window: ConcurrentDictionary.Count takes every bucket lock, too costly for every request.
        if (_windows.Count <= SweepThreshold)
        {
            return;
        }

        Interlocked.Increment(ref _sweeps);
        foreach (var (address, window) in _windows)
        {
            lock (window)
            {
                if (window.Times.Count == 0 || window.LastAt <= now - Window)
                {
                    // Marked under the lock, removed only if still this entry: a request holding it retries on a fresh one.
                    window.Removed = true;
                    _windows.TryRemove(new KeyValuePair<string, AddressWindow>(address, window));
                }
            }
        }
    }

    private sealed class AddressWindow
    {
        public Queue<DateTimeOffset> Times { get; } = new();

        public DateTimeOffset LastAt { get; set; }

        public bool Removed { get; set; }
    }
}
