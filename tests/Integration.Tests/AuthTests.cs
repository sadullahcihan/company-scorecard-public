using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

[Trait("Category", "Integration")]
public class AuthTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC1_OwnerAndViewer_SeeOwnOrganizationAndRole()
    {
        var owner = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        var viewer = await factory.SignedInClientAsync(SeededUsers.BoreasViewer, factory.ViewerPassword);

        var ownerMe = await (await owner.GetAsync("/api/me", Ct)).ReadJsonAsync();
        var viewerMe = await (await viewer.GetAsync("/api/me", Ct)).ReadJsonAsync();

        ownerMe.GetProperty("userName").GetString().ShouldBe("Selim Aydın");
        ownerMe.GetProperty("role").GetString().ShouldBe("Owner");
        ownerMe.GetProperty("organization").GetProperty("name").GetString().ShouldBe(SeededUsers.BoreasName);
        ownerMe.GetProperty("organization").GetProperty("timeZone").GetString().ShouldBe("Europe/Istanbul");
        ownerMe.GetProperty("organization").GetProperty("currency").GetString().ShouldBe("TRY");

        viewerMe.GetProperty("userName").GetString().ShouldBe("Ayşe Kara");
        viewerMe.GetProperty("role").GetString().ShouldBe("Viewer");
        viewerMe.GetProperty("organization").GetProperty("name").GetString().ShouldBe(SeededUsers.BoreasName);
    }

    [Fact]
    public async Task AC1_OtherOrganizationsOwner_SeesTheirOwnOrganization()
    {
        var kuzey = await factory.SignedInClientAsync(SeededUsers.KuzeyOwner, factory.OwnerPassword);

        var me = await (await kuzey.GetAsync("/api/me", Ct)).ReadJsonAsync();

        me.GetProperty("organization").GetProperty("name").GetString().ShouldBe(SeededUsers.KuzeyName);
    }

    [Fact]
    public async Task AC2_UnknownEmail_WrongPassword_WrongCase_SameProblem()
    {
        var client = factory.CreateClient();

        // A user on a lower-cost credential (spec 0013, CB-5; the legacy user of this case is gone with spec 0017): the wrong password looks exactly the same.
        var organization = await factory.CreateOrganizationAsync("ac2-lower-cost");
        var lowerCostUser = await UpgradeFixture.AddUserAsync(factory, organization, CompanyScorecard.Domain.Enums.Role.Sales, TestCredentials.V3At(factory.OwnerPassword, 100_000));
        object[] attempts =
        [
            new { email = "kimse@boreas.com.tr", password = factory.OwnerPassword },
            new { email = SeededUsers.BoreasOwner, password = factory.OwnerPassword + "x" },
            new { email = "Selim@boreas.com.tr", password = factory.OwnerPassword },
            new { email = lowerCostUser.Email, password = factory.OwnerPassword + "x" },
        ];

        var bodies = new List<string>();
        foreach (var attempt in attempts)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", attempt, Ct);
            await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
            var body = await response.Content.ReadAsStringAsync(Ct);
            body.ShouldNotContain("accessToken");
            bodies.Add(body);
        }

        bodies.Distinct().Count().ShouldBe(1, "every failure must look the same");
        var problem = await (await client.PostAsJsonAsync("/api/auth/login", attempts[0], Ct)).ReadJsonAsync();
        problem.GetProperty("detail").GetString().ShouldBe("E-posta veya şifre hatalı.");

        // Control: the exact e-mail with the right password signs in.
        (await client.PostAsJsonAsync("/api/auth/login", new { email = SeededUsers.BoreasOwner, password = factory.OwnerPassword }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC2_SuccessfulSignIn_ReturnsTokenValidForFifteenMinutes()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/auth/login", new { email = SeededUsers.BoreasOwner, password = factory.OwnerPassword }, Ct);

        var body = await response.ReadJsonAsync();
        body.GetProperty("accessToken").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("expiresAt").GetDateTimeOffset().ShouldBe(factory.Clock.GetUtcNow().AddMinutes(15));
    }
}
