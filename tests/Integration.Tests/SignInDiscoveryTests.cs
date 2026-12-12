using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0017, requirement 10 and AC-8: unknown addresses lock exactly like existing ones, and no body tells them apart.</summary>
[Trait("Category", "Integration")]
public class SignInDiscoveryTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC8_UnknownAddress_LocksAfterFive_IdenticalBody()
    {
        var (active, deactivated) = await UsersAsync("lock");
        var client = factory.CreateClient();
        factory.FreshClock();
        var lockBodies = new List<string>();

        foreach (var email in new[] { $"kimse-{Guid.NewGuid():N}@boreas.example", active, deactivated })
        {
            for (var i = 0; i < 4; i++)
            {
                await (await client.SignInAsync(email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
            }

            var fifth = await client.SignInAsync(email, "yanlis-sifre-123");
            await SignInLockTests.ShouldBeLockAsync(fifth);
            lockBodies.Add(await (await client.SignInAsync(email, factory.OwnerPassword)).Content.ReadAsStringAsync(Ct));
            lockBodies.Add(await fifth.Content.ReadAsStringAsync(Ct));
        }

        lockBodies.Distinct(StringComparer.Ordinal).Count().ShouldBe(1, "the lock body is byte-identical for unknown, active and deactivated");
    }

    [Fact]
    public async Task AC8_Generic401_ByteIdentical()
    {
        var (active, deactivated) = await UsersAsync("generic");
        var client = factory.CreateClient();
        factory.FreshClock();
        (string Email, string Password)[] attempts =
        [
            ($"kimse-{Guid.NewGuid():N}@boreas.example", factory.OwnerPassword),
            (active, "yanlis-sifre-123"),
            (deactivated, factory.OwnerPassword),
            (active.ToUpperInvariant(), factory.OwnerPassword),
        ];
        var bodies = new List<string>();

        foreach (var (email, password) in attempts)
        {
            var response = await client.SignInAsync(email, password);
            await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
            bodies.Add(await response.Content.ReadAsStringAsync(Ct));
        }

        bodies.Distinct(StringComparer.Ordinal).Count().ShouldBe(1);
        (await (await client.SignInAsync(active, "yanlis-sifre-123")).ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(AccountApi.GenericFailureText);
    }

    [Fact]
    public async Task AC8_NoRemainingCount()
    {
        var (active, _) = await UsersAsync("count");
        var client = factory.CreateClient();
        factory.FreshClock();

        for (var i = 0; i < 6; i++)
        {
            var response = await client.SignInAsync(active, "yanlis-sifre-123");
            var body = await response.ReadJsonAsync();

            body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ShouldBe(
                response.StatusCode == HttpStatusCode.TooManyRequests ? ["code", "detail", "status", "title", "type"] : ["detail", "status", "title", "type"]);
            body.GetProperty("detail").GetString()!.ShouldNotContain("kalan");
            body.GetProperty("detail").GetString()!.Any(c => char.IsDigit(c) && c != '1' && c != '5').ShouldBeFalse("no remaining count in the text");
            response.Headers.RetryAfter.ShouldBeNull();
        }
    }

    private async Task<(string Active, string Deactivated)> UsersAsync(string tag)
    {
        var organization = await factory.CreateOrganizationAsync("discovery-" + tag);
        var active = await factory.AddUserAsync(organization, Role.Sales, tag + "-active");
        var deactivated = await factory.AddUserAsync(organization, Role.Sales, tag + "-off");
        await factory.SetStatusAsync(deactivated.Id, UserStatus.Deactivated);
        return (active.Email, deactivated.Email);
    }
}
