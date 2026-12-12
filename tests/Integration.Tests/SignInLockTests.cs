using System.Net;
using System.Net.Http.Headers;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0017, requirement 9 and AC-7: the per-address-key lock, on the fake clock.</summary>
[Trait("Category", "Integration")]
public class SignInLockTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC7_WorkedExample_FakeClock()
    {
        var ceren = await NewUserAsync("ceren");
        var counter = new CountingHasher(factory.Hasher);
        var client = factory.WithCountingHasher(counter).CreateClient();
        var ten = factory.FreshClock();

        for (var minute = 0; minute < 4; minute++)
        {
            factory.Clock.SetUtcNow(ten.AddMinutes(minute));
            var failure = await client.SignInAsync(ceren.Email, "yanlis-sifre-123");
            await failure.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
            (await failure.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(AccountApi.GenericFailureText);
        }

        factory.Clock.SetUtcNow(ten.AddMinutes(5));
        await ShouldBeLockAsync(await client.SignInAsync(ceren.Email, "yanlis-sifre-123"));

        factory.Clock.SetUtcNow(ten.AddMinutes(10));
        counter.Clear();
        await ShouldBeLockAsync(await client.SignInAsync(ceren.Email, factory.OwnerPassword));
        counter.Verified.ShouldBeEmpty("no password is verified during the lock");

        factory.Clock.SetUtcNow(ten.AddMinutes(20));
        (await client.SignInAsync(ceren.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK, "15 minutes after the fifth failure");
    }

    [Fact]
    public async Task AC7_CaseVariant_SameLock()
    {
        var ceren = await NewUserAsync("case");
        var client = factory.CreateClient();
        factory.FreshClock();
        var upper = ceren.Email.ToUpperInvariant();

        for (var i = 0; i < 4; i++)
        {
            await (await client.SignInAsync(i % 2 == 0 ? ceren.Email : upper, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        await ShouldBeLockAsync(await client.SignInAsync(upper, "yanlis-sifre-123"));
        await ShouldBeLockAsync(await client.SignInAsync(ceren.Email, factory.OwnerPassword));
    }

    [Fact]
    public async Task AC7_SuccessResets()
    {
        var ceren = await NewUserAsync("reset");
        var client = factory.CreateClient();
        factory.FreshClock();

        for (var i = 0; i < 4; i++)
        {
            await (await client.SignInAsync(ceren.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        (await client.SignInAsync(ceren.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        for (var i = 0; i < 4; i++)
        {
            await (await client.SignInAsync(ceren.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        (await client.SignInAsync(ceren.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK, "four, a success, four: no lock");
    }

    [Fact]
    public async Task AC7_AgedOutFailure_NoLock()
    {
        var ceren = await NewUserAsync("aged");
        var client = factory.CreateClient();
        var ten = factory.FreshClock();

        for (var minute = 0; minute < 4; minute++)
        {
            factory.Clock.SetUtcNow(ten.AddMinutes(minute));
            await (await client.SignInAsync(ceren.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        factory.Clock.SetUtcNow(ten.AddMinutes(16));
        await (await client.SignInAsync(ceren.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await client.SignInAsync(ceren.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK, "the 10:00 failure has aged out");
    }

    [Fact]
    public async Task AC7_RestartKeepsLock()
    {
        var ceren = await NewUserAsync("restart");
        factory.FreshClock();
        await LockAsync(factory.CreateClient(), ceren.Email);

        // A new host on the same database: nothing of the lock lives in the API process.
        using var restarted = factory.WithWebHostBuilder(_ => { });
        await ShouldBeLockAsync(await restarted.CreateClient().SignInAsync(ceren.Email, factory.OwnerPassword));
    }

    [Fact]
    public async Task AC7_LockKeepsOpenSession()
    {
        var ceren = await NewUserAsync("open");
        factory.FreshClock();
        var session = await factory.SignedInClientAsync(ceren.Email, factory.OwnerPassword);

        await LockAsync(factory.CreateClient(), ceren.Email);

        (await session.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, "a lock does not end open sessions");
    }

    // Review R-1: a real clock has 100 ns ticks, PostgreSQL keeps microseconds. Every time below has sub-microsecond ticks, so a
    // reservation time that does not survive the round trip would be counted twice and lock before the fifth failure.
    [Fact]
    public async Task R1_SubMicrosecondClock_FourFailures_RightPasswordStillSignsIn()
    {
        var ceren = await NewUserAsync("ticks-ok");
        var client = factory.CreateClient();
        var ten = factory.FreshClock();

        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtcNow(ten.AddMinutes(i).AddTicks(1_234_567 + i));
            await (await client.SignInAsync(ceren.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        factory.Clock.SetUtcNow(ten.AddMinutes(4).AddTicks(7_654_321));
        (await client.SignInAsync(ceren.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK, "four failures do not lock");
    }

    [Fact]
    public async Task R1_SubMicrosecondClock_LocksAtExactlyTheFifth_FiveVerifications()
    {
        var ceren = await NewUserAsync("ticks-five");
        var counter = new CountingHasher(factory.Hasher);
        var client = factory.WithCountingHasher(counter).CreateClient();
        var ten = factory.FreshClock();

        for (var i = 0; i < 4; i++)
        {
            factory.Clock.SetUtcNow(ten.AddMinutes(i).AddTicks(1_234_567 + i));
            await (await client.SignInAsync(ceren.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        factory.Clock.SetUtcNow(ten.AddMinutes(4).AddTicks(7_654_321));
        await ShouldBeLockAsync(await client.SignInAsync(ceren.Email, "yanlis-sifre-123"));
        counter.Verified.Count.ShouldBe(5, "the fifth failure is verified, then locks");

        factory.Clock.SetUtcNow(ten.AddMinutes(5).AddTicks(3));
        await ShouldBeLockAsync(await client.SignInAsync(ceren.Email, factory.OwnerPassword));
        counter.Verified.Count.ShouldBe(5, "nothing is verified during the lock");
    }

    private async Task LockAsync(HttpClient client, string email)
    {
        for (var i = 0; i < 4; i++)
        {
            await (await client.SignInAsync(email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        await ShouldBeLockAsync(await client.SignInAsync(email, "yanlis-sifre-123"));
    }

    private async Task<(Guid Id, string Email)> NewUserAsync(string tag) =>
        await factory.AddUserAsync(await factory.CreateOrganizationAsync("lock-" + tag), Role.Finance, tag);

    internal static async Task ShouldBeLockAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType.ShouldBe(new MediaTypeHeaderValue("application/problem+json"));
        var body = await response.ReadJsonAsync();
        body.GetProperty("code").GetString().ShouldBe("SIGN_IN_LOCKED");
        body.GetProperty("detail").GetString().ShouldBe(AccountApi.LockText);
        body.TryGetProperty("accessToken", out _).ShouldBeFalse();
        response.Headers.RetryAfter.ShouldBeNull("no time left is revealed");
    }
}
