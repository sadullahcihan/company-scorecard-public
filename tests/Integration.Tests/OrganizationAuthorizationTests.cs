using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-8 at the API: Ayarlar belongs to the Owner alone; authorization runs before anything else.</summary>
[Trait("Category", "Integration")]
public class OrganizationAuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly string[] _readRoutes = ["/api/organization/settings", "/api/organization/users"];

    [Theory]
    [InlineData("Owner", HttpStatusCode.OK)]
    [InlineData("Sales", HttpStatusCode.Forbidden)]
    [InlineData("Finance", HttpStatusCode.Forbidden)]
    [InlineData("Viewer", HttpStatusCode.Forbidden)]
    public async Task AC8_Roles_OnEachReadRoute(string role, HttpStatusCode expected)
    {
        var organization = await factory.CreateOrganizationAsync("authz-" + role.ToLowerInvariant());
        var email = role switch
        {
            "Owner" => organization.OwnerEmail,
            "Sales" => organization.SalesEmail,
            "Finance" => organization.FinanceEmail,
            _ => organization.ViewerEmail,
        };
        var client = await factory.SignedInAsync(email);

        foreach (var route in _readRoutes)
        {
            var response = await client.GetAsync(route, Ct);

            response.StatusCode.ShouldBe(expected, $"{role} {route}");
            if (expected == HttpStatusCode.Forbidden)
            {
                await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
                (await response.Content.ReadAsStringAsync(Ct)).ShouldNotContain(organization.OwnerEmail); // nothing of the list leaks into the refusal
            }
        }
    }

    [Fact]
    public async Task AC8_NoSession_401OnEachReadRoute()
    {
        var anonymous = factory.CreateClient();

        foreach (var route in _readRoutes)
        {
            await (await anonymous.GetAsync(route, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }
    }

    [Theory]
    [InlineData("Owner", HttpStatusCode.OK)]
    [InlineData("Sales", HttpStatusCode.Forbidden)]
    [InlineData("Finance", HttpStatusCode.Forbidden)]
    [InlineData("Viewer", HttpStatusCode.Forbidden)]
    public async Task AC8_Roles_OnEachRoute(string role, HttpStatusCode expected)
    {
        var organization = await factory.CreateOrganizationAsync("authz-all-" + role.ToLowerInvariant());
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();
        var email = role switch
        {
            "Owner" => organization.OwnerEmail,
            "Sales" => organization.SalesEmail,
            "Finance" => organization.FinanceEmail,
            _ => organization.ViewerEmail,
        };
        var client = await factory.SignedInAsync(email);

        foreach (var route in _readRoutes)
        {
            (await client.GetAsync(route, Ct)).StatusCode.ShouldBe(expected, $"{role} GET {route}");
        }

        // The body is invalid on purpose for the refused roles: authorization comes before validation (T-6), so 403, not 400.
        var response = await client.PutSettingsAsync(expected == HttpStatusCode.OK ? "Yetkili Ad" : "", expected == HttpStatusCode.OK ? 2 : 0, seen.VersionOfSettings());

        response.StatusCode.ShouldBe(expected, $"{role} PUT");
        if (expected == HttpStatusCode.Forbidden)
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
            (await owner.GetSettingsAsync()).GetProperty("name").GetString().ShouldBe(organization.Name);
        }
    }

    [Fact]
    public async Task AC8_NoSession_401_OnTheSaveRoute()
    {
        var anonymous = factory.CreateClient();

        await (await anonymous.PutSettingsAsync("Oturumsuz", 1, 1)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }
}
