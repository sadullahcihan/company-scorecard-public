using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0012 AC-12: only the Owner may add users, change roles, deactivate or reactivate; the others are 403 and nothing is written; no session is 401.</summary>
[Trait("Category", "Integration")]
public class UserAdminAuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Theory]
    [InlineData("Sales")]
    [InlineData("Finance")]
    [InlineData("Viewer")]
    public async Task AC12_Roles_OnEachWriteRoute(string role)
    {
        var organization = await factory.CreateOrganizationAsync($"auth-{role}");
        var email = role switch { "Sales" => organization.SalesEmail, "Finance" => organization.FinanceEmail, _ => organization.ViewerEmail };
        var caller = await factory.SignedInAsync(email);
        var target = await factory.UserIdAsync(organization.ViewerEmail == email ? organization.SalesEmail : organization.ViewerEmail);
        var version = (await factory.UserRowAsync(target)).AccessVersion;

        var responses = new[]
        {
            await caller.AddUserAsync("Yetkisiz", "yetkisiz@yeni.example", "Sales"),
            await caller.ChangeRoleAsync(target, "Finance", version),
            await caller.DeactivateAsync(target, version),
            await caller.ReactivateAsync(target, version),
        };

        foreach (var response in responses)
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        }

        (await caller.GetAsync("/api/organization/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.UserCountAsync(organization)).ShouldBe(4);
        (await factory.UserEventsOfAsync(organization)).ShouldBeEmpty();
        (await factory.UserRowAsync(target)).AccessVersion.ShouldBe(version);
    }

    [Fact]
    public async Task AC12_OwnerSucceedsOnEachWriteRoute()
    {
        var organization = await factory.CreateOrganizationAsync("auth-owner");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var target = await factory.UserIdAsync(organization.FinanceEmail);

        (await owner.AddUserAsync("Yetkili", "yetkili@yeni.example", "Sales")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await owner.ChangeRoleAsync(target, "Viewer", await owner.UserVersionAsync(target))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.DeactivateAsync(target, await owner.UserVersionAsync(target))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.ReactivateAsync(target, await owner.UserVersionAsync(target))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC12_NoSession_401()
    {
        var anonymous = factory.CreateClient();
        var id = Guid.NewGuid();

        await (await anonymous.AddUserAsync("A", "a@b.example", "Sales")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await anonymous.ChangeRoleAsync(id, "Sales", 1)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await anonymous.DeactivateAsync(id, 1)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await anonymous.ReactivateAsync(id, 1)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC12_Authorization_RunsBeforeValidation_T6()
    {
        var organization = await factory.CreateOrganizationAsync("auth-t6");
        var viewer = await factory.SignedInAsync(organization.ViewerEmail);

        // An invalid body from a Viewer is 403, never the 400 that validation would give.
        await (await viewer.AddUserAsync("", "", null, "")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }
}
