using Microsoft.Extensions.Time.Testing;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>
/// The tests' fixed clock: a <see cref="FakeTimeProvider"/> that can also be set to an earlier moment (a
/// FakeTimeProvider never goes back, and test classes share one clock and run in no fixed order, so each
/// test sets the date it needs). Setting an earlier time starts a fresh FakeTimeProvider at that time.
/// </summary>
public sealed class SettableClock(DateTimeOffset start) : TimeProvider
{
    private FakeTimeProvider _inner = new(start);

    public override DateTimeOffset GetUtcNow() => _inner.GetUtcNow();

    public override long GetTimestamp() => _inner.GetTimestamp();

    public override long TimestampFrequency => _inner.TimestampFrequency;

    public void SetUtcNow(DateTimeOffset value)
    {
        if (value >= _inner.GetUtcNow())
        {
            _inner.SetUtcNow(value);
        }
        else
        {
            _inner = new FakeTimeProvider(value);
        }
    }

    public void Advance(TimeSpan delta) => _inner.Advance(delta);
}
