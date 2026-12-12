using System.Net;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0017, requirement 13 and AC-11 (replaces the legacy halves of spec 0013 CB-3, CB-5 and CB-7): a stored credential in the
/// legacy HMAC-SHA512 shape never signs in, is never upgraded, and costs the same one verification as an unknown address.
/// </summary>
[Trait("Category", "Integration")]
public class LegacyCredentialTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Password = "Eski-bicim-sifresi-2026";

    [Fact]
    public async Task AC11_LegacyCredential_RightPassword_Generic401_NoUpgrade()
    {
        var organization = await factory.CreateOrganizationAsync("ac11-legacy");
        var legacy = AccountApi.LegacyShapeOf(Password);
        var user = await UpgradeFixture.AddUserAsync(factory, organization, Role.Sales, legacy);
        var client = factory.CreateClient();
        var unknown = await client.SignInAsync("kimse-ac11@boreas.com.tr", Password);

        var response = await client.SignInAsync(user.Email, Password);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldNotContain("accessToken");
        body.ShouldBe(await unknown.Content.ReadAsStringAsync(Ct), "the generic 401, byte-identical");
        var stored = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        stored.Hash.ShouldBe(legacy.Hash, "never upgraded");
        stored.Salt.ShouldBe(legacy.Salt);
        (await factory.FailuresOfAsync(user.Email)).Count.ShouldBe(1, "one failed attempt counted for the address key");
    }

    [Fact]
    public async Task AC11_WrongPassword_OneVerificationForEveryone()
    {
        var organization = await factory.CreateOrganizationAsync("ac11-cost");
        var legacyUser = await UpgradeFixture.AddUserAsync(factory, organization, Role.Finance, AccountApi.LegacyShapeOf(Password));
        var counter = new CountingHasher(factory.Hasher);
        var client = factory.WithCountingHasher(counter).CreateClient();
        (string Email, string Password)[] attempts =
        [
            ("kimse-ac11-cost@boreas.com.tr", Password),
            (organization.OwnerEmail, Password),
            (legacyUser.Email, Password + "x"),
            (legacyUser.Email, Password),
        ];

        foreach (var (email, password) in attempts)
        {
            counter.Clear();

            await (await client.SignInAsync(email, password)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

            counter.Verified.Count.ShouldBe(1, email);
            var info = PasswordCredentialFormat.Describe(counter.Verified[0]);
            info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3, email);
            info.IterationCount.ShouldBe(PasswordHashing.CurrentIterationCount, email);
        }
    }
}
