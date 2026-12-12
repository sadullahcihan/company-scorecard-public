using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0019, requirement 7 and AC-7: of two simultaneous resets of one user exactly one succeeds.</summary>
[Trait("Category", "Integration")]
public class PasswordResetConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const int ParallelRuns = 25;

    [Fact]
    public async Task AC7_TwoParallelResets_ExactlyOne_OneEvent()
    {
        var organization = await factory.CreateOrganizationAsync("reset-parallel");
        var first = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(organization.OwnerEmail);

        for (var run = 0; run < ParallelRuns; run++)
        {
            var user = await factory.AddUserAsync(organization, Role.Sales, $"p{run}");
            var version = await first.UserVersionAsync(user.Id);

            var results = await Task.WhenAll(
                first.ResetPasswordAsync(user.Id, version, "birinci-gecici-1"),
                second.ResetPasswordAsync(user.Id, version, "ikinci-gecici-2"));

            results.Select(r => (int)r.StatusCode).Order().ToList().ShouldBe([200, 409]);
            (await factory.UserEventsAsync(user.Id)).Count(e => e.Event == "PasswordReset").ShouldBe(1);
            (await factory.CredentialStateAsync(user.Id)).AccessVersion.ShouldBe(version + 1);
            var winner = results[0].StatusCode == HttpStatusCode.OK ? "birinci-gecici-1" : "ikinci-gecici-2";
            (await factory.CreateClient().SignInAsync(user.Email, winner)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }
}
