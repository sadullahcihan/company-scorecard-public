using System.Net;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0017, requirements 2–5 and AC-1 to AC-3: changing one's own password on Hesabım.</summary>
[Trait("Category", "Integration")]
public class PasswordChangeTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string NewPassword = "bir uzun cümle yeni şifre";

    [Fact]
    public async Task AC1_OtherSessionGets401_ChangingSessionContinues()
    {
        var ceren = await NewUserAsync(Role.Finance, "ceren");
        var changing = await factory.SignedInClientAsync(ceren.Email, factory.OwnerPassword);
        var other = await factory.SignedInClientAsync(ceren.Email, factory.OwnerPassword);
        var oldToken = changing.DefaultRequestHeaders.Authorization;

        await changing.UseReplacementTokenAsync(await changing.ChangePasswordAsync(factory.OwnerPassword, NewPassword));

        (await changing.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, "the session that changed keeps working");
        (await changing.GetAsync("/api/scorecard/karne?period=quarter", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var ended = await other.GetAsync("/api/me", Ct);
        await ended.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await ended.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(AccountApi.SessionEndedText);
        var stale = factory.CreateClient();
        stale.DefaultRequestHeaders.Authorization = oldToken;
        await (await stale.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC1_NewSignsIn_OldGeneric401()
    {
        var ceren = await NewUserAsync(Role.Finance, "signin");
        var client = await factory.SignedInClientAsync(ceren.Email, factory.OwnerPassword);

        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword));

        var old = await factory.CreateClient().SignInAsync(ceren.Email, factory.OwnerPassword);
        await old.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await old.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(AccountApi.GenericFailureText);
        (await factory.CreateClient().SignInAsync(ceren.Email, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var stored = await factory.CredentialStateAsync(ceren.Id);
        var info = PasswordCredentialFormat.Describe(new PasswordCredential(stored.Hash, stored.Salt));
        (info.Kind, info.IterationCount).ShouldBe((PasswordCredentialKind.IdentityV3, PasswordHashing.CurrentIterationCount));
    }

    [Fact]
    public async Task AC1_OtherUserUnaffected()
    {
        var organization = await factory.CreateOrganizationAsync("change-other");
        var ceren = await factory.AddUserAsync(organization, Role.Finance, "ceren");
        var colleague = await factory.SignedInAsync(organization.SalesEmail);
        var client = await factory.SignedInClientAsync(ceren.Email, factory.OwnerPassword);

        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword));

        (await colleague.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.CreateClient().SignInAsync(organization.SalesEmail, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Sales)]
    [InlineData(Role.Finance)]
    [InlineData(Role.Viewer)]
    public async Task AC1_EveryRole_ChangesOwn(Role role)
    {
        var user = await NewUserAsync(role, "role");
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);

        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword));

        (await (await client.GetAsync("/api/me", Ct)).ReadJsonAsync()).GetProperty("role").GetString().ShouldBe(role.ToString());
        (await factory.CreateClient().SignInAsync(user.Email, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC2_Server400_NamesField_NothingChanged_NoEvent()
    {
        var user = await NewUserAsync(Role.Sales, "rules");
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
        var before = await factory.CredentialStateAsync(user.Id);
        (string? Current, string? New, string? Repeat, string Field, string Message)[] cases =
        [
            ("", NewPassword, NewPassword, "CurrentPassword", "Mevcut şifreni yaz."),
            (factory.OwnerPassword, "123456789", "123456789", "NewPassword", "Şifre en az 10 karakter olmalı."),
            (factory.OwnerPassword, new string('x', 129), new string('x', 129), "NewPassword", "Şifre en çok 128 karakter olabilir."),
            (factory.OwnerPassword, NewPassword, NewPassword + "!", "NewPasswordRepeat", "Şifreler aynı değil."),
            (factory.OwnerPassword, factory.OwnerPassword, factory.OwnerPassword, "NewPassword", "Yeni şifre mevcut şifreyle aynı olamaz."),
        ];

        foreach (var (current, next, repeat, field, message) in cases)
        {
            var response = await client.ChangePasswordAsync(current, next, repeat);

            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, field);
            (await response.FieldErrorsAsync())[field].ShouldBe([message]);
        }

        var after = await factory.CredentialStateAsync(user.Id);
        after.Hash.ShouldBe(before.Hash);
        after.AccessVersion.ShouldBe(before.AccessVersion);
        (await factory.UserEventsAsync(user.Id)).ShouldBeEmpty();
        (await factory.FailuresOfAsync(user.Email)).ShouldBeEmpty("a refused form is not a failed attempt");
        (await client.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC2_SpacesKept_SignsInOnlyWithThem()
    {
        var user = await NewUserAsync(Role.Viewer, "spaces");
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
        const string spaced = "  ön ve arka boşluk  ";

        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(factory.OwnerPassword, spaced));

        await (await factory.CreateClient().SignInAsync(user.Email, spaced.Trim())).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await factory.CreateClient().SignInAsync(user.Email, spaced)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC3_WrongCurrent_CredentialByteIdentical_NoEvent()
    {
        var user = await NewUserAsync(Role.Finance, "wrong");
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
        var before = await factory.CredentialStateAsync(user.Id);

        var response = await client.ChangePasswordAsync("yanlis-mevcut-sifre", NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors.Keys.ShouldBe(["CurrentPassword"]);
        errors["CurrentPassword"].ShouldBe(["Mevcut şifre hatalı."]);
        var after = await factory.CredentialStateAsync(user.Id);
        after.Hash.ShouldBe(before.Hash);
        after.Salt.ShouldBe(before.Salt);
        after.AccessVersion.ShouldBe(before.AccessVersion);
        (await factory.UserEventsAsync(user.Id)).ShouldBeEmpty();
        (await factory.FailuresOfAsync(user.Email)).Count.ShouldBe(1, "a wrong current password is a failed attempt");
        (await client.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC3_FourSignInsAndOneWrongCurrent_Lock_SessionKeeps()
    {
        var user = await NewUserAsync(Role.Finance, "lock");
        factory.FreshClock();
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
        for (var i = 0; i < 4; i++)
        {
            await (await factory.CreateClient().SignInAsync(user.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        var fifth = await client.ChangePasswordAsync("yanlis-mevcut-sifre", NewPassword);
        await ShouldBeChangeLockAsync(fifth);

        var before = await factory.CredentialStateAsync(user.Id);
        await ShouldBeChangeLockAsync(await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword));
        (await factory.CredentialStateAsync(user.Id)).Hash.ShouldBe(before.Hash, "refused even with the right current password");
        await SignInLockTests.ShouldBeLockAsync(await factory.CreateClient().SignInAsync(user.Email, factory.OwnerPassword));
        (await client.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, "the session is not ended");
        (await factory.UserEventsAsync(user.Id)).ShouldBeEmpty();
    }

    // Review R-3: a current password longer than sign-in accepts (200) is answered as a wrong one, never verified and never counted.
    [Fact]
    public async Task R3_OverlongCurrent_AnsweredAsWrong_NotVerified_NotCounted()
    {
        var user = await NewUserAsync(Role.Finance, "overlong");
        var counter = new CountingHasher(factory.Hasher);
        var host = factory.WithCountingHasher(counter);
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(user.Email, factory.OwnerPassword));
        var before = await factory.CredentialStateAsync(user.Id);
        counter.Clear();

        var response = await client.ChangePasswordAsync(new string('a', 201), NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors.Keys.ShouldBe(["CurrentPassword"]);
        errors["CurrentPassword"].ShouldBe(["Mevcut şifre hatalı."]);
        counter.Verified.ShouldBeEmpty("an over-long password is never hashed");
        (await factory.FailuresOfAsync(user.Email)).ShouldBeEmpty("an over-long password is not counted");
        (await factory.CredentialStateAsync(user.Id)).Hash.ShouldBe(before.Hash);
        (await factory.UserEventsAsync(user.Id)).ShouldBeEmpty();

        var atTheCap = await client.ChangePasswordAsync(new string('a', 200), NewPassword);
        (await atTheCap.FieldErrorsAsync())["CurrentPassword"].ShouldBe(["Mevcut şifre hatalı."]);
        counter.Verified.Count.ShouldBe(1, "200 characters are verified as usual");
        (await factory.FailuresOfAsync(user.Email)).Count.ShouldBe(1, "and a wrong one is counted");
    }

    internal static async Task ShouldBeChangeLockAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        var body = await response.ReadJsonAsync();
        body.GetProperty("code").GetString().ShouldBe("SIGN_IN_LOCKED");
        body.GetProperty("detail").GetString().ShouldBe(AccountApi.ChangeLockText);
    }

    private async Task<(Guid Id, string Email)> NewUserAsync(Role role, string tag) =>
        await factory.AddUserAsync(await factory.CreateOrganizationAsync("change-" + tag), role, tag);
}
