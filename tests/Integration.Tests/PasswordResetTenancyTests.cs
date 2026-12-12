using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0019, requirement 6 and AC-6: a reset reaches only users of the caller's organization; an organization id in the request is ignored.</summary>
[Trait("Category", "Integration")]
public class PasswordResetTenancyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Temporary = "gecici-sifre-12";

    [Fact]
    public async Task AC6_OtherOrganization_404_ByteIdentical()
    {
        var a = await factory.CreateOrganizationAsync("reset-ten-a");
        var b = await factory.CreateOrganizationAsync("reset-ten-b");
        var victim = await factory.AddUserAsync(b, Role.Sales, "victim");
        factory.FreshClock();
        await factory.LockAsync(victim.Email);
        var owner = await factory.SignedInAsync(a.OwnerEmail);
        var before = await factory.CredentialStateAsync(victim.Id);
        var failuresBefore = await factory.FailuresOfAsync(victim.Email);

        var response = await owner.ResetPasswordAsync(victim.Id, before.AccessVersion, Temporary);
        var unknown = await owner.ResetPasswordAsync(Guid.NewGuid(), before.AccessVersion, Temporary);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldBe(await unknown.Content.ReadAsStringAsync(Ct));
        var after = await factory.CredentialStateAsync(victim.Id);
        after.Fingerprint().ShouldBe(before.Fingerprint());
        (await factory.FailuresOfAsync(victim.Email)).ShouldBe(failuresBefore);
        (await factory.CreateClient().SignInAsync(victim.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests, "the lock row is untouched");
        (await factory.UserEventsAsync(victim.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC6_OrganizationIdInRequestIgnored()
    {
        var a = await factory.CreateOrganizationAsync("reset-ten-c");
        var b = await factory.CreateOrganizationAsync("reset-ten-d");
        var victim = await factory.AddUserAsync(b, Role.Sales, "victim");
        var own = await factory.AddUserAsync(a, Role.Sales, "own");
        var owner = await factory.SignedInAsync(a.OwnerEmail);
        var before = await factory.CredentialStateAsync(victim.Id);

        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/organization/users/{victim.Id}/password-reset?organizationId={b.Id}")
        {
            Content = JsonContent.Create(new { version = before.AccessVersion, temporaryPassword = Temporary, organizationId = b.Id }),
        };
        request.Headers.Add("X-Organization-Id", b.Id.ToString());
        (await owner.SendAsync(request, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var withOwn = new HttpRequestMessage(HttpMethod.Post, $"/api/organization/users/{own.Id}/password-reset?organizationId={b.Id}")
        {
            Content = JsonContent.Create(new { version = await owner.UserVersionAsync(own.Id), temporaryPassword = Temporary, organizationId = b.Id }),
        };
        withOwn.Headers.Add("X-Organization-Id", b.Id.ToString());
        (await owner.SendAsync(withOwn, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = await factory.CredentialStateAsync(victim.Id);
        after.Fingerprint().ShouldBe(before.Fingerprint());
        (await factory.UserEventsAsync(own.Id)).Select(e => e.OrganizationId).ShouldBe([a.Id]);
    }
}
