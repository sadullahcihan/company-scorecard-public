using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-7 at the API: an Owner reads only the organization of the token, whatever a request says about another one.</summary>
[Trait("Category", "Integration")]
public class OrganizationTenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC7_OwnerOfA_ReadsOnlyA_WhateverIdsSay()
    {
        var a = await factory.CreateOrganizationAsync("iso-a");
        var b = await factory.CreateOrganizationAsync("iso-b");
        await factory.AddNamedUserAsync(b, Role.Owner, "B Gizli Sahip");
        var owner = await factory.SignedInAsync(a.OwnerEmail);
        owner.DefaultRequestHeaders.Add("X-Organization-Id", b.Id.ToString());

        var settings = await (await owner.GetAsync($"/api/organization/settings?organizationId={b.Id}", Ct)).ReadJsonAsync();
        var users = await (await owner.GetAsync($"/api/organization/users?organizationId={b.Id}&organization={b.Id}", Ct)).ReadJsonAsync();

        settings.GetProperty("name").GetString().ShouldBe(a.Name);
        var emails = users.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("email").GetString()).ToList();
        emails.ShouldBe([a.OwnerEmail, a.SalesEmail, a.FinanceEmail, a.ViewerEmail], ignoreOrder: true);
        emails.ShouldNotContain(b.OwnerEmail);
        users.GetProperty("count").GetInt32().ShouldBe(4);
        users.GetProperty("ownerCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC7_OwnerOfB_SeesOnlyB()
    {
        var a = await factory.CreateOrganizationAsync("iso-a2");
        var b = await factory.CreateOrganizationAsync("iso-b2");
        await factory.AddNamedUserAsync(a, Role.Owner, "A Gizli Sahip");
        var owner = await factory.SignedInAsync(b.OwnerEmail);

        var settings = await owner.GetSettingsAsync();
        var users = await (await owner.GetAsync("/api/organization/users", Ct)).ReadJsonAsync();

        settings.GetProperty("name").GetString().ShouldBe(b.Name);
        users.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("email").GetString())
            .ShouldBe([b.OwnerEmail, b.SalesEmail, b.FinanceEmail, b.ViewerEmail], ignoreOrder: true);
    }

    [Fact]
    public async Task AC7_OwnerOfA_ReadsAndSavesOnlyA_WhateverIdsSay()
    {
        var a = await factory.CreateOrganizationAsync("iso-save-a");
        var b = await factory.CreateOrganizationAsync("iso-save-b");
        var owner = await factory.SignedInAsync(a.OwnerEmail);
        owner.DefaultRequestHeaders.Add("X-Organization-Id", b.Id.ToString());
        var seen = await owner.GetSettingsAsync();

        var response = await owner.PutAsJsonAsync(
            $"/api/organization/settings?organizationId={b.Id}",
            new { name = "A Yeni Ad", fiscalYearStartMonth = 5, version = seen.VersionOfSettings(), organizationId = b.Id, id = b.Id },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("name").GetString().ShouldBe("A Yeni Ad");
        (await factory.OrganizationEventsAsync(a)).Count.ShouldBe(2);
        (await factory.OrganizationEventsAsync(b)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC7_BUntouched_ProfileUsersVersion()
    {
        var a = await factory.CreateOrganizationAsync("iso-untouched-a");
        var b = await factory.CreateOrganizationAsync("iso-untouched-b");
        var ownerB = await factory.SignedInAsync(b.OwnerEmail);
        var profileBefore = (await ownerB.GetSettingsAsync()).GetRawText();
        var usersBefore = (await (await ownerB.GetAsync("/api/organization/users", Ct)).ReadJsonAsync()).GetRawText();
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        ownerA.DefaultRequestHeaders.Add("X-Organization-Id", b.Id.ToString());
        var seen = await ownerA.GetSettingsAsync();

        // Even A's current version carried into a body that names B changes nothing of B's.
        (await ownerA.PutAsJsonAsync("/api/organization/settings", new { name = "Sadece A", fiscalYearStartMonth = 9, version = seen.VersionOfSettings(), organizationId = b.Id }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ownerB.GetSettingsAsync()).GetRawText().ShouldBe(profileBefore); // name, month, version
        (await (await ownerB.GetAsync("/api/organization/users", Ct)).ReadJsonAsync()).GetRawText().ShouldBe(usersBefore);
    }
}
