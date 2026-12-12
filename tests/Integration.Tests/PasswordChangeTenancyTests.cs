using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0017, requirement 16 and AC-14: a user changes only their own password; ids in the request are ignored.</summary>
[Trait("Category", "Integration")]
public class PasswordChangeTenancyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC14_OtherUserOrOrgIdInRequest_OnlyCallerChanges()
    {
        var a = await factory.CreateOrganizationAsync("tenancy-a");
        var b = await factory.CreateOrganizationAsync("tenancy-b");
        var caller = await factory.AddUserAsync(a, Role.Sales, "caller");
        var sameOrg = await factory.UserIdAsync(a.OwnerEmail);
        var otherOrg = await factory.UserIdAsync(b.OwnerEmail);
        var client = await factory.SignedInClientAsync(caller.Email, factory.OwnerPassword);
        var before = await UpgradeFixture.AllUsersAsync(factory);
        const string next = "yalnızca kendi şifrem";

        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/me/password?userId={otherOrg}&organizationId={b.Id}")
        {
            Content = JsonContent.Create(new
            {
                currentPassword = factory.OwnerPassword,
                newPassword = next,
                newPasswordRepeat = next,
                userId = sameOrg,
                id = otherOrg,
                organizationId = b.Id,
            }),
        };
        request.Headers.Add("X-User-Id", otherOrg.ToString());
        request.Headers.Add("X-Organization-Id", b.Id.ToString());
        var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var after = await UpgradeFixture.AllUsersAsync(factory);
        after.Count.ShouldBe(before.Count);
        after.Where(row => !row.SameAs(before.Single(old => old.Id == row.Id))).Select(row => row.Id).ShouldBe([caller.Id], "only the caller's credential changes");
        (await factory.CreateClient().SignInAsync(caller.Email, next)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.CreateClient().SignInAsync(b.OwnerEmail, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.UserEventsAsync(otherOrg)).ShouldBeEmpty();
        (await factory.UserEventsAsync(sameOrg)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC14_NoSession_401()
    {
        var before = await UpgradeFixture.AllUsersAsync(factory);

        await (await factory.CreateClient().ChangePasswordAsync(factory.OwnerPassword, "kimsenin şifresi değil")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        var after = await UpgradeFixture.AllUsersAsync(factory);
        after.ShouldAllBe(row => row.SameAs(before.Single(old => old.Id == row.Id)));
    }
}
