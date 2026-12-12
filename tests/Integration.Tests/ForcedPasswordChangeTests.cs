using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0017, requirements 6–7 and AC-4/AC-5: a user added by the Owner replaces the initial password before anything else.</summary>
[Trait("Category", "Integration")]
public class ForcedPasswordChangeTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Initial = UserAdminApi.NewUserPassword;
    private const string Own = "elifin kendi uzun şifresi";

    [Fact]
    public async Task AC4_RestrictedSession_EveryOtherEndpoint403_NoData()
    {
        var organization = await factory.CreateOrganizationAsync("forced-403");
        var elif = await factory.AddThroughOwnerAsync(organization, "Owner", "elif");
        var client = await factory.SignedInClientAsync(elif.Email, Initial);

        var me = await (await client.GetAsync("/api/me", Ct)).ReadJsonAsync();
        me.GetProperty("passwordChangeRequired").GetBoolean().ShouldBeTrue();
        me.GetProperty("email").GetString().ShouldBe(elif.Email);

        foreach (var route in AccountApi.AuthenticatedGets)
        {
            await ShouldBeRestrictedAsync(await client.GetAsync(route, Ct), route);
        }

        await ShouldBeRestrictedAsync(await client.PostQuoteAsync(factory, organization.CustomerId), "POST /api/quotes");
        await ShouldBeRestrictedAsync(await client.AddUserAsync("Biri", $"biri-{Guid.NewGuid():N}@ilk.example", "Sales"), "POST users");
        (await factory.QuotesOfAsync(organization.Name)).ShouldBeEmpty("nothing was written");
    }

    [Fact]
    public async Task AC4_AfterChange_SameSessionFullRole_InitialGeneric401()
    {
        var organization = await factory.CreateOrganizationAsync("forced-after");
        var elif = await factory.AddThroughOwnerAsync(organization, "Finance", "after");
        var client = await factory.SignedInClientAsync(elif.Email, Initial);

        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(Initial, Own));

        (await (await client.GetAsync("/api/me", Ct)).ReadJsonAsync()).GetProperty("passwordChangeRequired").GetBoolean().ShouldBeFalse();
        (await client.GetAsync("/api/scorecard/karne?period=quarter", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/jobs", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var initial = await factory.CreateClient().SignInAsync(elif.Email, Initial);
        await initial.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await initial.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(AccountApi.GenericFailureText);
        var later = await factory.SignedInClientAsync(elif.Email, Own);
        (await (await later.GetAsync("/api/me", Ct)).ReadJsonAsync()).GetProperty("passwordChangeRequired").GetBoolean().ShouldBeFalse();
        (await later.GetAsync("/api/scorecard/karne?period=quarter", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, "later sign-ins go straight to the Karne");
    }

    [Fact]
    public async Task AC4_SignOutThenInitial_RestrictedAgain()
    {
        var organization = await factory.CreateOrganizationAsync("forced-again");
        var elif = await factory.AddThroughOwnerAsync(organization, "Viewer", "again");
        _ = await factory.SignedInClientAsync(elif.Email, Initial);

        // "Çıkış yap" drops the token in the app; a later sign-in with the initial password is restricted again.
        var again = await factory.SignedInClientAsync(elif.Email, Initial);

        (await (await again.GetAsync("/api/me", Ct)).ReadJsonAsync()).GetProperty("passwordChangeRequired").GetBoolean().ShouldBeTrue();
        await ShouldBeRestrictedAsync(await again.GetAsync("/api/scorecard/karne?period=quarter", Ct), "karne");
    }

    [Fact]
    public async Task AC5_WrongInitial_CountsTowardLock()
    {
        var organization = await factory.CreateOrganizationAsync("forced-wrong");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "wrong");
        var client = await factory.SignedInClientAsync(elif.Email, Initial);

        var response = await client.ChangePasswordAsync("yanlis-ilk-sifre", Own);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync())["CurrentPassword"].ShouldBe(["Kurum sahibinin verdiği şifre hatalı."]);
        (await factory.FailuresOfAsync(elif.Email)).Count.ShouldBe(1);
        (await factory.CredentialStateAsync(elif.Id)).Required.ShouldBeTrue();
    }

    // Review R-3: in a restricted session an over-long initial password reads as a wrong one too, and is not counted.
    [Fact]
    public async Task R3_OverlongInitial_AnsweredAsWrong_NotCounted()
    {
        var organization = await factory.CreateOrganizationAsync("forced-overlong");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "overlong");
        var client = await factory.SignedInClientAsync(elif.Email, Initial);

        var response = await client.ChangePasswordAsync(new string('a', 201), Own);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync())["CurrentPassword"].ShouldBe(["Kurum sahibinin verdiği şifre hatalı."]);
        (await factory.FailuresOfAsync(elif.Email)).ShouldBeEmpty();
        (await factory.CredentialStateAsync(elif.Id)).Required.ShouldBeTrue();
    }

    [Fact]
    public async Task AC5_NewEqualsInitial_Refused()
    {
        var organization = await factory.CreateOrganizationAsync("forced-same");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "same");
        var client = await factory.SignedInClientAsync(elif.Email, Initial);

        var response = await client.ChangePasswordAsync(Initial, Initial);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync())["NewPassword"].ShouldBe(["Yeni şifre mevcut şifreyle aynı olamaz."]);
        (await factory.CredentialStateAsync(elif.Id)).Required.ShouldBeTrue();
    }

    [Fact]
    public async Task AC5_ExistingUsers_NotRequired()
    {
        foreach (var email in new[] { SeededUsers.BoreasOwner, SeededUsers.BoreasViewer, SeededUsers.KuzeySales })
        {
            var client = await factory.SignedInAsAsync(email);
            (await (await client.GetAsync("/api/me", Ct)).ReadJsonAsync()).GetProperty("passwordChangeRequired").GetBoolean().ShouldBeFalse(email);
            (await client.GetAsync("/api/scorecard/karne?period=quarter", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, email);
        }
    }

    [Fact]
    public async Task AC5_DeactivatedWhileRestricted_401()
    {
        var organization = await factory.CreateOrganizationAsync("forced-off");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "off");
        var client = await factory.SignedInClientAsync(elif.Email, Initial);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.DeactivateAsync(elif.Id, await owner.UserVersionAsync(elif.Id))).StatusCode.ShouldBe(HttpStatusCode.OK);

        await (await client.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await client.ChangePasswordAsync(Initial, Own)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC5_RestrictedSessionExpiresAt15Min()
    {
        var organization = await factory.CreateOrganizationAsync("forced-expiry");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "expiry");
        var client = await factory.SignedInClientAsync(elif.Email, Initial);

        factory.Clock.Advance(TimeSpan.FromMinutes(14));
        (await client.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await (await client.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    internal static async Task ShouldBeRestrictedAsync(HttpResponseMessage response, string what)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, what);
        var body = await response.ReadJsonAsync();
        body.GetProperty("code").GetString().ShouldBe("PASSWORD_CHANGE_REQUIRED", what);
        body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray().ShouldBe(["code", "detail", "status", "title", "type"], what);
    }
}
