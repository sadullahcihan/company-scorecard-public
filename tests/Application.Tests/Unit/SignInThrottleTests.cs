using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Auth.Commands.Login;
using CompanyScorecard.Application.Features.Auth.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Services.SignIn;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.WebAPI.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Shouldly;
using ThrottleRow = CompanyScorecard.Domain.Entities.SignInThrottle;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0017, requirements 9–11 (plan R1): the per-address-key lock, on a fake clock and an in-memory row store with versions.</summary>
[Trait("Category", "Unit")]
public class SignInThrottleTests
{
    private const string Email = "ceren@boreas.example";
    private static readonly DateTimeOffset _ten = new(2026, 12, 11, 7, 0, 0, TimeSpan.Zero); // 10:00 Istanbul

    private readonly FakeTimeProvider _clock = new(_ten);
    private readonly InMemoryThrottleRepository _rows = new();
    private readonly Services.SignIn.SignInThrottle _throttle;

    public SignInThrottleTests()
    {
        _throttle = new Services.SignIn.SignInThrottle(_rows, _clock);
    }

    [Fact]
    public async Task AC7_FifthFailureWithin15Minutes_Locks_For15MinutesFromTheFifth()
    {
        for (var minute = 0; minute < 4; minute++)
        {
            At(minute);
            (await FailAsync()).ShouldBe(SignInFailureOutcome.Counted);
        }

        At(5);
        (await FailAsync()).ShouldBe(SignInFailureOutcome.LockedNow);

        At(10);
        (await _throttle.ReserveAsync(Email, Ct)).ShouldBeNull("locked: nothing is reserved, so nothing is verified");
        At(19, 59);
        (await _throttle.ReserveAsync(Email, Ct)).ShouldBeNull();
        At(20);
        (await _throttle.ReserveAsync(Email, Ct)).ShouldNotBeNull("15 minutes after the fifth failure");
    }

    [Fact]
    public async Task AC7_AfterTheLock_CountStartsAtZero()
    {
        for (var i = 0; i < 5; i++)
        {
            await FailAsync();
        }

        At(20);
        for (var i = 0; i < 4; i++)
        {
            (await FailAsync()).ShouldBe(SignInFailureOutcome.Counted);
        }

        (await FailAsync()).ShouldBe(SignInFailureOutcome.LockedNow);
    }

    [Fact]
    public async Task AC7_CaseVariant_SameKey()
    {
        for (var i = 0; i < 4; i++)
        {
            await FailAsync(i % 2 == 0 ? Email : "  CEREN@boreas.example ");
        }

        (await FailAsync("Ceren@Boreas.Example")).ShouldBe(SignInFailureOutcome.LockedNow);
        (await _throttle.ReserveAsync(Email, Ct)).ShouldBeNull();
    }

    [Fact]
    public async Task AC7_SuccessResets()
    {
        for (var i = 0; i < 4; i++)
        {
            await FailAsync();
        }

        var reservation = (await _throttle.ReserveAsync(Email, Ct)).ShouldNotBeNull();
        await _throttle.ResetAsync(reservation, Ct);

        for (var i = 0; i < 4; i++)
        {
            (await FailAsync()).ShouldBe(SignInFailureOutcome.Counted);
        }
    }

    [Fact]
    public async Task AC3_Clear_LiftsARunningLock_AndStartsAtZero()
    {
        for (var i = 0; i < 5; i++)
        {
            await FailAsync();
        }

        (await _throttle.ReserveAsync(Email, Ct)).ShouldBeNull();

        await _throttle.ClearAsync("  CEREN@boreas.example ", Ct);

        for (var i = 0; i < 4; i++)
        {
            (await FailAsync()).ShouldBe(SignInFailureOutcome.Counted);
        }
    }

    [Fact]
    public async Task AC3_Clear_RemovesTheCount_OtherKeysAndMissingRowUntouched()
    {
        for (var i = 0; i < 3; i++)
        {
            await FailAsync();
            await FailAsync("selim@boreas.example");
        }

        await _throttle.ClearAsync(Email, Ct);
        await _throttle.ClearAsync("kimse@boreas.example", Ct);

        for (var i = 0; i < 4; i++)
        {
            (await FailAsync()).ShouldBe(SignInFailureOutcome.Counted);
        }

        (await FailAsync("selim@boreas.example")).ShouldBe(SignInFailureOutcome.Counted); // 4th: its 3 failures stayed
        (await FailAsync("selim@boreas.example")).ShouldBe(SignInFailureOutcome.LockedNow);
    }

    [Fact]
    public async Task AC7_AgedOutFailure_NoLock()
    {
        for (var minute = 0; minute < 4; minute++)
        {
            At(minute);
            await FailAsync();
        }

        At(16);
        (await FailAsync()).ShouldBe(SignInFailureOutcome.Counted, "the 10:00 failure has aged out");
    }

    [Fact]
    public async Task AC9_FiveReservationsInFlight_TheSixthIsLocked()
    {
        var reservations = new List<SignInReservation>();
        for (var i = 0; i < 5; i++)
        {
            reservations.Add((await _throttle.ReserveAsync(Email, Ct)).ShouldNotBeNull());
        }

        (await _throttle.ReserveAsync(Email, Ct)).ShouldBeNull("at most 5 verifications before the lock");
    }

    [Fact]
    public async Task AC9_ConflictingWrite_IsRetried_NotLost()
    {
        _rows.FailNextSaves = 3;

        (await _throttle.ReserveAsync(Email, Ct)).ShouldNotBeNull();

        _rows.Single().Failures.Count.ShouldBe(1);
    }

    // Review R-1: the store keeps microseconds (PostgreSQL timestamptz) while the clock has 100 ns ticks.
    [Fact]
    public async Task R1_MicrosecondStore_SubMicrosecondClock_LocksAtExactlyTheFifth()
    {
        _rows.TruncateToMicroseconds = true;
        for (var i = 0; i < 4; i++)
        {
            _clock.SetUtcNow(_ten.AddMinutes(i).AddTicks(1_234_567 + i));
            (await FailAsync()).ShouldBe(SignInFailureOutcome.Counted, $"failure {i + 1} is below the lock");
            _rows.Single().Failures.Count.ShouldBe(i + 1, "each failure is counted once");
        }

        _clock.SetUtcNow(_ten.AddMinutes(4).AddTicks(7_654_321));
        (await FailAsync()).ShouldBe(SignInFailureOutcome.LockedNow);
    }

    // Review R-2: a reservation whose password was right but whose request failed is withdrawn; nothing else changes.
    [Fact]
    public async Task R2_Release_RemovesOnlyThatAttempt()
    {
        At(0);
        await FailAsync();
        At(1);
        await FailAsync();
        At(2);
        var reservation = (await _throttle.ReserveAsync(Email, Ct)).ShouldNotBeNull();
        _rows.Single().Failures.Count.ShouldBe(3, "in flight, the attempt counts");

        await _throttle.ReleaseAsync(reservation, Ct);

        _rows.Single().Failures.ShouldBe([_ten, _ten.AddMinutes(1)]);
    }

    [Fact]
    public async Task R2_Release_NeverLiftsALock()
    {
        for (var minute = 0; minute < 4; minute++)
        {
            At(minute);
            await FailAsync();
        }

        At(4);
        var fifth = (await _throttle.ReserveAsync(Email, Ct)).ShouldNotBeNull();
        (await _throttle.RecordFailureAsync(fifth, Ct)).ShouldBe(SignInFailureOutcome.LockedNow);
        await _throttle.ReleaseAsync(fifth, Ct);

        (await _throttle.ReserveAsync(Email, Ct)).ShouldBeNull("the lock stands");
    }

    [Fact]
    public async Task R1_StoresOnlyTheSha256OfTheAddressKey()
    {
        await FailAsync();

        var row = _rows.Single();
        row.KeyHash.Length.ShouldBe(32);
        row.KeyHash.ShouldBe(SignInKey.Of("CEREN@BOREAS.EXAMPLE"));
    }

    [Fact]
    public async Task AC8_LockedUnknownAndExisting_ZeroVerifications()
    {
        var hasher = new CountingHasher(new IdentityPasswordCredentialHasher());
        var existing = new User { Id = Guid.NewGuid(), Email = Email, Role = Role.Finance };
        var credential = hasher.Create("dogru-sifre-123");
        existing.PasswordHash = credential.Hash;
        existing.PasswordSalt = credential.Salt;
        var users = Substitute.For<IUserRepository>();
        users.FindByEmailForSignInAsync(Email, Arg.Any<CancellationToken>()).Returns(existing);
        var handler = new LoginCommandHandler(
            users, Substitute.For<IAccessTokenFactory>(), new AuthBusinessRules(hasher), hasher, _throttle, NullLogger<LoginCommandHandler>.Instance);

        foreach (var email in new[] { Email, "kimse@boreas.example" })
        {
            for (var i = 0; i < 4; i++)
            {
                await Should.ThrowAsync<AuthenticationFailedException>(() => handler.Handle(new LoginCommand(email, "yanlis-sifre-123"), Ct));
            }

            await Should.ThrowAsync<SignInLockedException>(() => handler.Handle(new LoginCommand(email, "yanlis-sifre-123"), Ct));
            hasher.Verified.Clear();
            users.ClearReceivedCalls();

            var locked = await Should.ThrowAsync<SignInLockedException>(() => handler.Handle(new LoginCommand(email, "dogru-sifre-123"), Ct));

            hasher.Verified.ShouldBeEmpty($"no verification during the lock ({email})");
            await users.DidNotReceive().FindByEmailForSignInAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
            locked.Message.ShouldBe("Çok fazla hatalı deneme. Bu e-posta adresiyle giriş 15 dakika kapalı; sonra yeniden dene. Şifreni hatırlamıyorsan kurum sahibine başvur.");
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void At(int minute, int second = 0) => _clock.SetUtcNow(_ten.AddMinutes(minute).AddSeconds(second));

    private async Task<SignInFailureOutcome> FailAsync(string email = Email)
    {
        var reservation = (await _throttle.ReserveAsync(email, Ct)).ShouldNotBeNull();
        return await _throttle.RecordFailureAsync(reservation, Ct);
    }

    /// <summary>Rows by key with a version that every save checks, like xmin.</summary>
    private sealed class InMemoryThrottleRepository : ISignInThrottleRepository
    {
        private readonly Dictionary<string, ThrottleRow> _rows = [];
        private uint _version;

        public int FailNextSaves { get; set; }

        /// <summary>Stores times as PostgreSQL <c>timestamptz</c> does: microseconds, the 100 ns ticks below them dropped.</summary>
        public bool TruncateToMicroseconds { get; set; }

        public ThrottleRow Single() => _rows.Values.Single();

        public Task<ThrottleRow?> FindAsync(byte[] keyHash, CancellationToken cancellationToken) =>
            Task.FromResult(_rows.TryGetValue(Convert.ToHexString(keyHash), out var row) ? Copy(row) : null);

        public Task<bool> TrySaveAsync(ThrottleRow row, bool isNew, CancellationToken cancellationToken)
        {
            if (FailNextSaves > 0)
            {
                FailNextSaves--;
                return Task.FromResult(false);
            }

            var key = Convert.ToHexString(row.KeyHash);
            var exists = _rows.TryGetValue(key, out var current);
            if (isNew ? exists : !exists || current!.Version != row.Version)
            {
                return Task.FromResult(false);
            }

            var saved = Copy(row);
            if (TruncateToMicroseconds)
            {
                saved.Failures = [.. saved.Failures.Select(Microseconds)];
                saved.LockedUntil = saved.LockedUntil is { } until ? Microseconds(until) : null;
                saved.UpdatedAt = Microseconds(saved.UpdatedAt);
            }

            saved.Version = ++_version;
            _rows[key] = saved;
            return Task.FromResult(true);
        }

        public Task<bool> TryDeleteAsync(ThrottleRow row, CancellationToken cancellationToken)
        {
            var key = Convert.ToHexString(row.KeyHash);
            if (!_rows.TryGetValue(key, out var current) || current.Version != row.Version)
            {
                return Task.FromResult(false);
            }

            _rows.Remove(key);
            return Task.FromResult(true);
        }

        public Task SweepAsync(DateTimeOffset idleSince, DateTimeOffset now, int limit, CancellationToken cancellationToken) => Task.CompletedTask;

        private static DateTimeOffset Microseconds(DateTimeOffset time) => new(time.Ticks - (time.Ticks % 10), time.Offset);

        private static ThrottleRow Copy(ThrottleRow row) => new()
        {
            KeyHash = row.KeyHash,
            Failures = [.. row.Failures],
            LockedUntil = row.LockedUntil,
            UpdatedAt = row.UpdatedAt,
            Version = row.Version,
        };
    }

    private sealed class CountingHasher(IPasswordCredentialHasher inner) : IPasswordCredentialHasher
    {
        public List<PasswordCredential> Verified { get; } = [];

        public PasswordCredential Dummy => inner.Dummy;

        public PasswordCredential Create(string password) => inner.Create(password);

        public PasswordCheck Verify(PasswordCredential stored, string password)
        {
            Verified.Add(stored);
            return inner.Verify(stored, password);
        }
    }
}
