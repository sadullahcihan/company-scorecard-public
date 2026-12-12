using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0012 AC-11: the organization comes from the token alone — a user of another organization is "not found", and nothing of it is touched.</summary>
[Trait("Category", "Integration")]
public class UserAdminTenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC11_OwnerOfA_ListsOnlyA()
    {
        var a = await factory.CreateOrganizationAsync("iso-list-a");
        var b = await factory.CreateOrganizationAsync("iso-list-b");
        var owner = await factory.SignedInAsync(a.OwnerEmail);

        var list = await owner.ListUsersAsync();

        list.GetProperty("count").GetInt32().ShouldBe(4);
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("email").GetString()).ShouldBe(
            [a.OwnerEmail, a.SalesEmail, a.FinanceEmail, a.ViewerEmail], ignoreOrder: true);
        list.GetRawText().ShouldNotContain(b.OwnerEmail);
    }

    [Fact]
    public async Task AC11_OwnerOfB_SeesOnlyB()
    {
        var a = await factory.CreateOrganizationAsync("iso-see-a");
        var b = await factory.CreateOrganizationAsync("iso-see-b");
        var owner = await factory.SignedInAsync(b.OwnerEmail);

        var list = await owner.ListUsersAsync();

        list.GetRawText().ShouldContain(b.OwnerEmail);
        list.GetRawText().ShouldNotContain(a.OwnerEmail);
    }

    [Fact]
    public async Task AC11_RoleDeactivateReactivate_ByIdOfB_404_BUntouched()
    {
        var a = await factory.CreateOrganizationAsync("iso-write-a");
        var b = await factory.CreateOrganizationAsync("iso-write-b");
        var owner = await factory.SignedInAsync(a.OwnerEmail);
        var salesOfB = await factory.UserIdAsync(b.SalesEmail);
        var before = await factory.UserRowAsync(salesOfB);

        var role = await owner.ChangeRoleAsync(salesOfB, "Viewer", before.AccessVersion);
        var deactivate = await owner.DeactivateAsync(salesOfB, before.AccessVersion);
        var reactivate = await owner.ReactivateAsync(salesOfB, before.AccessVersion);

        foreach (var response in new[] { role, deactivate, reactivate })
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        }

        var after = await factory.UserRowAsync(salesOfB);
        (after.Role, after.Status, after.AccessVersion).ShouldBe((Role.Sales, UserStatus.Active, before.AccessVersion));
        (await factory.UserEventsAsync(salesOfB)).ShouldBeEmpty();
        (await factory.UserEventsOfAsync(b)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC11_UnknownId_SameAs_AnotherOrganizationsId()
    {
        var a = await factory.CreateOrganizationAsync("iso-same-a");
        var b = await factory.CreateOrganizationAsync("iso-same-b");
        var owner = await factory.SignedInAsync(a.OwnerEmail);

        var unknown = await owner.ChangeRoleAsync(Guid.NewGuid(), "Viewer", 1);
        var other = await owner.ChangeRoleAsync(await factory.UserIdAsync(b.SalesEmail), "Viewer", 1);

        (await unknown.Content.ReadAsStringAsync(Ct)).ShouldBe(await other.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task AC11_Add_WithOrgIdOfB_InBodyQueryHeader_CreatesInA()
    {
        var a = await factory.CreateOrganizationAsync("iso-add-a");
        var b = await factory.CreateOrganizationAsync("iso-add-b");
        var owner = await factory.SignedInAsync(a.OwnerEmail);
        owner.DefaultRequestHeaders.Add("X-Organization-Id", b.Id.ToString());
        var email = $"tenant.{Guid.NewGuid():N}@yeni.example";

        var response = await owner.PostAsJsonAsync(
            $"/api/organization/users?organizationId={b.Id}",
            new { fullName = "Kiracı Testi", email, role = "Viewer", password = UserAdminApi.NewUserPassword, organizationId = b.Id },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await response.ChangedUserIdAsync();
        (await factory.UserRowAsync(id)).OrganizationId.ShouldBe(a.Id);
        (await factory.UserCountAsync(b)).ShouldBe(4);
        (await factory.UserEventsOfAsync(b)).ShouldBeEmpty();
    }
}
