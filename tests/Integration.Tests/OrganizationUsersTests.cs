using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-9 at the API: the Kullanıcılar list — order, contract, counts, no secret, no e-mail in logs.</summary>
[Trait("Category", "Integration")]
public class OrganizationUsersTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC9_OrderByRoleThenTurkishName()
    {
        var organization = await factory.CreateOrganizationAsync("users-order");
        await factory.AddNamedUserAsync(organization, Role.Owner, "Çelik Kaya");
        await factory.AddNamedUserAsync(organization, Role.Owner, "Aydın Demir");
        await factory.AddNamedUserAsync(organization, Role.Sales, "İpek Yıldız");
        await factory.AddNamedUserAsync(organization, Role.Sales, "Işık Arslan");
        await factory.AddNamedUserAsync(organization, Role.Viewer, "Ahmet Gör");
        await factory.AddNamedUserAsync(organization, Role.Finance, "Zeynep Mali");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var body = await (await owner.GetAsync("/api/organization/users", Ct)).ReadJsonAsync();

        var rows = body.GetProperty("items").EnumerateArray().Select(i => (Role: i.GetProperty("role").GetString(), Name: i.GetProperty("fullName").GetString())).ToList();
        rows.Select(r => r.Role).ShouldBe(["Owner", "Owner", "Owner", "Sales", "Sales", "Sales", "Finance", "Finance", "Viewer", "Viewer"]);
        rows.Where(r => r.Role == "Owner").Select(r => r.Name).Take(2).ShouldBe(["Aydın Demir", "Çelik Kaya"]); // Ç after A
        rows.Where(r => r.Role == "Sales").Select(r => r.Name).Take(2).ShouldBe(["Işık Arslan", "İpek Yıldız"]); // I before İ
        rows.Where(r => r.Role == "Viewer").Select(r => r.Name).First().ShouldBe("Ahmet Gör");
    }

    [Fact]
    public async Task AC9_ContractFieldsOnly_NoSecret()
    {
        var organization = await factory.CreateOrganizationAsync("users-contract");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.GetAsync("/api/organization/users", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.EnumerateObject().Select(p => p.Name).ShouldBe(["items", "count", "ownerCount", "deactivatedCount"], ignoreOrder: true);
        foreach (var item in body.GetProperty("items").EnumerateArray())
        {
            item.EnumerateObject().Select(p => p.Name).ShouldBe(["id", "fullName", "email", "role", "status", "version", "isCurrentUser"], ignoreOrder: true);
        }

        var raw = await response.Content.ReadAsStringAsync(Ct);
        raw.ShouldNotContain("password", Case.Insensitive);
        raw.ShouldNotContain("hash", Case.Insensitive);
        raw.ShouldNotContain("salt", Case.Insensitive);
        raw.ShouldNotContain("token", Case.Insensitive);
    }

    [Fact]
    public async Task AC1_List_ActiveByRoleThenName_DeactivatedLastByName()
    {
        var organization = await factory.CreateOrganizationAsync("users-deactivated-order");
        var finance = await factory.AddNamedUserAsync(organization, Role.Finance, "Çağla Mali");
        var owner2 = await factory.AddNamedUserAsync(organization, Role.Owner, "Zeki Sahip");
        var viewer = await factory.AddNamedUserAsync(organization, Role.Viewer, "Ali Gör");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var financeId = await factory.UserIdAsync(finance);
        (await owner.DeactivateAsync(financeId, await owner.UserVersionAsync(financeId))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var viewerId = await factory.UserIdAsync(viewer);
        (await owner.DeactivateAsync(viewerId, await owner.UserVersionAsync(viewerId))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var body = await owner.ListUsersAsync();

        var rows = body.GetProperty("items").EnumerateArray().Select(i => (Status: i.GetProperty("status").GetString(), Name: i.GetProperty("fullName").GetString(), Role: i.GetProperty("role").GetString())).ToList();
        rows.SkipWhile(r => r.Status == "Active").ShouldAllBe(r => r.Status == "Deactivated");
        var deactivated = rows.Where(r => r.Status == "Deactivated").Select(r => r.Name).ToList();
        deactivated.ShouldBe(["Ali Gör", "Çağla Mali"]); // by name only, whatever the role
        rows.Where(r => r.Status == "Active").Select(r => r.Name).ShouldBe(rows.Where(r => r.Status == "Active").OrderBy(r => r.Role == "Owner" ? 0 : r.Role == "Sales" ? 1 : r.Role == "Finance" ? 2 : 3).ThenBy(r => r.Name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), false)).Select(r => r.Name));
        owner2.ShouldNotBeNull();
    }

    [Fact]
    public async Task AC1_Counts_ActiveOwners_Deactivated()
    {
        var organization = await factory.CreateOrganizationAsync("users-count-statuses");
        var secondOwner = await factory.AddNamedUserAsync(organization, Role.Owner, "İkinci Sahip");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var secondId = await factory.UserIdAsync(secondOwner);
        var viewerId = await factory.UserIdAsync(organization.ViewerEmail);
        (await owner.DeactivateAsync(secondId, await owner.UserVersionAsync(secondId))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.DeactivateAsync(viewerId, await owner.UserVersionAsync(viewerId))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var body = await owner.ListUsersAsync();

        body.GetProperty("count").GetInt32().ShouldBe(5);
        body.GetProperty("ownerCount").GetInt32().ShouldBe(1); // a deactivated Owner is not an active Owner
        body.GetProperty("deactivatedCount").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AC9_CountsAndIsCurrentUser()
    {
        var organization = await factory.CreateOrganizationAsync("users-counts");
        var secondOwnerEmail = await factory.AddNamedUserAsync(organization, Role.Owner, "İkinci Sahip");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(secondOwnerEmail);

        var body = await (await owner.GetAsync("/api/organization/users", Ct)).ReadJsonAsync();
        var asSecond = await (await second.GetAsync("/api/organization/users", Ct)).ReadJsonAsync();

        body.GetProperty("count").GetInt32().ShouldBe(5);
        body.GetProperty("ownerCount").GetInt32().ShouldBe(2);
        body.GetProperty("items").GetArrayLength().ShouldBe(5);
        var current = body.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("isCurrentUser").GetBoolean()).ToList();
        current.ShouldHaveSingleItem().GetProperty("email").GetString().ShouldBe(organization.OwnerEmail);
        asSecond.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("isCurrentUser").GetBoolean()).GetProperty("email").GetString().ShouldBe(secondOwnerEmail);
    }

    [Fact]
    public async Task AC9_NoEmailInLogs()
    {
        var organization = await factory.CreateOrganizationAsync("users-logs");
        var logs = new CapturingLoggerProvider();
        var logged = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var client = logged.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));
        var emails = new[] { organization.OwnerEmail, organization.SalesEmail, organization.FinanceEmail, organization.ViewerEmail };

        // Logging started after the sign-in (which logs no e-mail either, but is not this criterion): only this request counts.
        var before = logs.Entries.Count;
        var response = await client.GetAsync("/api/organization/users", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var entries = logs.Entries.Skip(before).ToList();
        entries.ShouldNotBeEmpty(); // the request is logged at all (name, user id, outcome)
        foreach (var email in emails)
        {
            entries.ShouldNotContain(entry => entry.ToString().Contains(email, StringComparison.OrdinalIgnoreCase), string.Join(Environment.NewLine, entries));
        }
    }
}
