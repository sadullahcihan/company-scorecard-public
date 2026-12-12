using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0017, requirement 11 and AC-9: at most 5 verifications per address key before the lock, however many attempts arrive at once; of two
/// simultaneous password changes of one user exactly one is stored.
/// </summary>
[Trait("Category", "Integration")]
public class SignInConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC9_TwentyParallelWrong_AtMostFiveVerifications()
    {
        var organization = await factory.CreateOrganizationAsync("parallel-lock");
        var counter = new CountingHasher(factory.Hasher);
        var host = factory.WithCountingHasher(counter);
        factory.FreshClock();

        for (var run = 0; run < 25; run++)
        {
            var user = await factory.AddUserAsync(organization, Role.Finance, $"run{run}");
            counter.Clear();

            var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => host.CreateClient().SignInAsync(user.Email, "yanlis-sifre-123")));

            var verifications = counter.Verified.Count;
            verifications.ShouldBeLessThanOrEqualTo(5, $"run {run}");
            responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Unauthorized || r.StatusCode == HttpStatusCode.TooManyRequests);
            responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests).ShouldBeGreaterThanOrEqualTo(20 - verifications, $"run {run}: every attempt beyond gets the lock");
            responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).ShouldBeLessThanOrEqualTo(4, $"run {run}");
            await SignInLockTests.ShouldBeLockAsync(await host.CreateClient().SignInAsync(user.Email, factory.OwnerPassword));
        }
    }

    [Fact]
    public async Task AC9_TwoParallelChanges_ExactlyOneStored_OneEvent()
    {
        var organization = await factory.CreateOrganizationAsync("parallel-change");
        for (var run = 0; run < 5; run++)
        {
            var user = await factory.AddUserAsync(organization, Role.Sales, $"change{run}");
            var first = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
            var second = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
            var before = await factory.CredentialStateAsync(user.Id);

            var responses = await Task.WhenAll(
                first.ChangePasswordAsync(factory.OwnerPassword, "birinci yeni şifre"),
                second.ChangePasswordAsync(factory.OwnerPassword, "ikinci yeni şifre"));

            responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1, $"run {run}");
            responses.Single(r => r.StatusCode != HttpStatusCode.OK).StatusCode.ShouldBeOneOf(HttpStatusCode.Conflict, HttpStatusCode.BadRequest);
            var after = await factory.CredentialStateAsync(user.Id);
            after.AccessVersion.ShouldBe(before.AccessVersion + 1);
            var stored = new CompanyScorecard.Application.Services.Passwords.PasswordCredential(after.Hash, after.Salt);
            var winners = new[] { "birinci yeni şifre", "ikinci yeni şifre" }
                .Count(p => factory.Hasher.Verify(stored, p) != CompanyScorecard.Application.Services.Passwords.PasswordCheck.Failed);
            winners.ShouldBe(1, "exactly one new password is stored");
            (await factory.UserEventsAsync(user.Id)).Count.ShouldBe(1);
        }
    }
}
