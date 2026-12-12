using CompanyScorecard.WebAPI.Security;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0017, requirement 12, review R-5: the per-address window's idle sweep runs at most once per window and loses no count.</summary>
[Trait("Category", "Unit")]
public class SignInAddressLimiterTests
{
    private static readonly DateTimeOffset _ten = new(2026, 12, 11, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public void R5_TwentyPerMinute_TheTwentyFirstRefused()
    {
        var clock = new FakeTimeProvider(_ten);
        var limiter = new SignInAddressLimiter(clock);

        for (var i = 0; i < SignInAddressLimiter.PermitLimit; i++)
        {
            limiter.TryAcquire("10.0.0.1").ShouldBeTrue();
        }

        limiter.TryAcquire("10.0.0.1").ShouldBeFalse();
        limiter.TryAcquire("10.0.0.2").ShouldBeTrue("another address is not limited");
        clock.Advance(SignInAddressLimiter.Window);
        limiter.TryAcquire("10.0.0.1").ShouldBeTrue("after the minute");
    }

    [Fact]
    public void R5_SweepRunsAtMostOncePerWindow_NotPerRequest()
    {
        var clock = new FakeTimeProvider(_ten);
        var limiter = new SignInAddressLimiter(clock);
        Fill(limiter, 10_001);

        for (var i = 0; i < 1_000; i++)
        {
            limiter.TryAcquire($"busy-{i}").ShouldBeTrue();
        }

        limiter.Sweeps.ShouldBe(0, "above the threshold, still no sweep per request");
        clock.Advance(TimeSpan.FromSeconds(30));
        limiter.TryAcquire("half-a-minute").ShouldBeTrue();
        limiter.Sweeps.ShouldBe(0, "the next sweep is not due within the window");
        limiter.TrackedAddresses.ShouldBe(11_002);

        clock.Advance(TimeSpan.FromSeconds(31));
        limiter.TryAcquire("after-the-window").ShouldBeTrue();
        limiter.Sweeps.ShouldBe(1);
        limiter.TrackedAddresses.ShouldBe(2, "every address idle for a window is dropped");

        Fill(limiter, 10_001);
        clock.Advance(TimeSpan.FromSeconds(59));
        limiter.TryAcquire("again").ShouldBeTrue();
        limiter.Sweeps.ShouldBe(1, "one sweep per window period");
    }

    [Fact]
    public void R5_SweptWhileCounting_NoCountLost()
    {
        const int Addresses = 10_001;
        for (var round = 0; round < 20; round++)
        {
            var clock = new FakeTimeProvider(_ten);
            var limiter = new SignInAddressLimiter(clock);
            Fill(limiter, Addresses);
            clock.Advance(SignInAddressLimiter.Window); // every address is idle now: the sweep below drops them while they count again

            // One request per address, in parallel: the first one's sweep runs while the others look up and count on the same entries.
            Parallel.For(0, Addresses, i => limiter.TryAcquire($"scan-{i}").ShouldBeTrue());

            // A count made on an entry the sweep had already dropped would be lost, and that address would get one request too many.
            var overLimit = Enumerable.Range(0, Addresses)
                .Where(i => Enumerable.Range(0, SignInAddressLimiter.PermitLimit).Count(_ => limiter.TryAcquire($"scan-{i}")) != SignInAddressLimiter.PermitLimit - 1)
                .ToList();
            overLimit.ShouldBeEmpty($"round {round}: every request of the window is counted");
        }
    }

    private static void Fill(SignInAddressLimiter limiter, int count)
    {
        for (var i = 0; i < count; i++)
        {
            limiter.TryAcquire($"scan-{i}");
        }
    }
}
