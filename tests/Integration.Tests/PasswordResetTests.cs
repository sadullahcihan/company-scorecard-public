using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0019, requirements 3–7 and AC-1, AC-2, AC-4, AC-5, AC-7: an Owner sets a temporary password for another user.</summary>
[Trait("Category", "Integration")]
public class PasswordResetTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Temporary = "gecici-sifre-12";
    private const string Own = "kendi yeni şifrem 123";
    private const string RefusedText = "Bu kullanıcının şifresi sıfırlanamaz.";

    [Fact]
    public async Task AC1_OldSessionGets401_Restricted_ThenKarne()
    {
        var organization = await factory.CreateOrganizationAsync("reset-1");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "mert");
        var mertClient = await factory.SignedInClientAsync(mert.Email, factory.OwnerPassword);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = await factory.UserRowAsync(mert.Id);

        var response = await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), Temporary);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        (await response.ChangedUserIdAsync()).ShouldBe(mert.Id);
        var ended = await mertClient.GetAsync("/api/me", Ct);
        await ended.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await ended.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(AccountApi.SessionEndedText);
        await (await mertClient.GetAsync("/api/quotes", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        await (await factory.CreateClient().SignInAsync(mert.Email, factory.OwnerPassword)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        var restricted = await factory.SignedInClientAsync(mert.Email, Temporary);
        (await restricted.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await restricted.GetAsync("/api/quotes", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await restricted.UseReplacementTokenAsync(await restricted.ChangePasswordAsync(Temporary, Own));
        (await restricted.GetAsync("/api/scorecard/karne?period=quarter", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.UserEventsAsync(mert.Id)).Select(e => e.Event).ShouldBe(["PasswordReset", "InitialPasswordSet"]);

        var after = await factory.UserRowAsync(mert.Id);
        (after.Role, after.Status, after.FullName, after.Email).ShouldBe((before.Role, before.Status, before.FullName, before.Email));
    }

    [Fact]
    public async Task AC1_OldPasswordGeneric401()
    {
        var organization = await factory.CreateOrganizationAsync("reset-old");
        var mert = await factory.AddUserAsync(organization, Role.Finance, "old");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var old = await factory.CreateClient().SignInAsync(mert.Email, factory.OwnerPassword);
        await old.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await old.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(AccountApi.GenericFailureText);
        (await factory.CredentialStateAsync(mert.Id)).Required.ShouldBeTrue();
    }

    [Fact]
    public async Task AC1_OtherUsersUnaffected()
    {
        var organization = await factory.CreateOrganizationAsync("reset-others");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "mert");
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await sales.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC1_TargetDataByteIdentical()
    {
        var organization = await factory.CreateOrganizationAsync("reset-data");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "mert");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = await factory.UserRowAsync(mert.Id);

        (await owner.ResetPasswordAsync(mert.Id, before.AccessVersion, Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = await factory.UserRowAsync(mert.Id);
        (after.OrganizationId, after.Role, after.Status, after.FullName, after.Email, after.EmailKey)
            .ShouldBe((before.OrganizationId, before.Role, before.Status, before.FullName, before.Email, before.EmailKey));
        after.AccessVersion.ShouldBe(before.AccessVersion + 1);
        after.PasswordChangeRequired.ShouldBeTrue();
    }

    [Fact]
    public async Task AC2_OwnerTarget_SameOutcome_OwnerCountUnchanged()
    {
        var organization = await factory.CreateOrganizationAsync("reset-owner");
        var derya = await factory.AddNamedUserAsync(organization, Role.Owner, "Derya Sahip");
        var deryaId = await factory.UserIdAsync(derya);
        var deryaClient = await factory.SignedInClientAsync(derya, factory.OwnerPassword);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.ResetPasswordAsync(deryaId, await owner.UserVersionAsync(deryaId), Temporary);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await deryaClient.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await factory.SignedInClientAsync(derya, Temporary)).ShouldNotBeNull();
        (await response.ReadJsonAsync()).GetProperty("ownerCount").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AC2_RestrictedSessionEnded()
    {
        var organization = await factory.CreateOrganizationAsync("reset-restricted");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "restr");
        var restricted = await factory.SignedInClientAsync(elif.Email, UserAdminApi.NewUserPassword);
        (await restricted.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.ResetPasswordAsync(elif.Id, await owner.UserVersionAsync(elif.Id), Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await (await restricted.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await factory.CredentialStateAsync(elif.Id)).Required.ShouldBeTrue();
        (await factory.SignedInClientAsync(elif.Email, Temporary)).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123456789")]
    public async Task AC4_Refused_400_Field_CredentialByteIdentical_NoEvent(string? password)
    {
        var organization = await factory.CreateOrganizationAsync("reset-rules");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "rules");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = await factory.CredentialStateAsync(mert.Id);

        await AssertRefusedAsync(password, "Şifre en az 10 karakter olmalı.");
        await AssertRefusedAsync(new string('x', 129), "Şifre en çok 128 karakter olabilir.");

        var after = await factory.CredentialStateAsync(mert.Id);
        after.Fingerprint().ShouldBe(before.Fingerprint());
        (await factory.UserEventsAsync(mert.Id)).ShouldBeEmpty();

        async Task AssertRefusedAsync(string? text, string expected)
        {
            var response = await owner.ResetPasswordAsync(mert.Id, before.AccessVersion, text);
            await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
            var errors = await response.FieldErrorsAsync();
            errors.Single(e => string.Equals(e.Key, "temporaryPassword", StringComparison.OrdinalIgnoreCase)).Value.ShouldBe([expected]);
        }
    }

    [Fact]
    public async Task AC4_Boundaries_10And128_Accepted()
    {
        var organization = await factory.CreateOrganizationAsync("reset-bounds");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        foreach (var length in new[] { 10, 128 })
        {
            var user = await factory.AddUserAsync(organization, Role.Viewer, $"b{length}");
            var password = new string('k', length);
            (await owner.ResetPasswordAsync(user.Id, await owner.UserVersionAsync(user.Id), password)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await factory.CreateClient().SignInAsync(user.Email, password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task AC4_SpacesKept_SignInOnlyWithThem()
    {
        var organization = await factory.CreateOrganizationAsync("reset-spaces");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "spaces");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        const string spaced = "  bosluklu şifre  ";

        (await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), spaced)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await (await factory.CreateClient().SignInAsync(mert.Email, spaced.Trim())).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await factory.CreateClient().SignInAsync(mert.Email, spaced)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(Role.Sales)]
    [InlineData(Role.Finance)]
    [InlineData(Role.Viewer)]
    public async Task AC5_SalesFinanceViewer_403_NothingChanged(Role role)
    {
        var organization = await factory.CreateOrganizationAsync("reset-403-" + role);
        var mert = await factory.AddUserAsync(organization, Role.Sales, "target");
        var email = role switch { Role.Sales => organization.SalesEmail, Role.Finance => organization.FinanceEmail, _ => organization.ViewerEmail };
        var client = await factory.SignedInAsync(email);
        var before = await factory.CredentialStateAsync(mert.Id);

        var response = await client.ResetPasswordAsync(mert.Id, before.AccessVersion, Temporary);

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        var after = await factory.CredentialStateAsync(mert.Id);
        after.Fingerprint().ShouldBe(before.Fingerprint());
        (await factory.UserEventsAsync(mert.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC5_RestrictedOwnerSession_403_NothingChanged()
    {
        var organization = await factory.CreateOrganizationAsync("reset-restricted-actor");
        var elif = await factory.AddThroughOwnerAsync(organization, "Owner", "elif");
        var restricted = await factory.SignedInClientAsync(elif.Email, UserAdminApi.NewUserPassword);
        var mert = await factory.AddUserAsync(organization, Role.Sales, "target");
        var before = await factory.CredentialStateAsync(mert.Id);

        var response = await restricted.ResetPasswordAsync(mert.Id, before.AccessVersion, Temporary);

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        (await factory.CredentialStateAsync(mert.Id)).Fingerprint().ShouldBe(before.Fingerprint());
        (await factory.UserEventsAsync(mert.Id)).ShouldBeEmpty();
        (await factory.SignedInClientAsync(mert.Email, factory.OwnerPassword)).ShouldNotBeNull();
    }

    [Fact]
    public async Task AC5_NoSession_401()
    {
        var response = await factory.CreateClient().ResetPasswordAsync(Guid.NewGuid(), 1, Temporary);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC5_SelfOrDeactivated_400_NoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("reset-refused");
        var gone = await factory.AddUserAsync(organization, Role.Sales, "gone");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        (await owner.DeactivateAsync(gone.Id, await owner.UserVersionAsync(gone.Id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var goneBefore = await factory.CredentialStateAsync(gone.Id);
        var ownerBefore = await factory.CredentialStateAsync(organization.OwnerId);

        var self = await owner.ResetPasswordAsync(organization.OwnerId, ownerBefore.AccessVersion, Temporary);
        var deactivated = await owner.ResetPasswordAsync(gone.Id, goneBefore.AccessVersion, Temporary);

        await self.ShouldBePlainProblemAsync(HttpStatusCode.BadRequest, RefusedText);
        await deactivated.ShouldBePlainProblemAsync(HttpStatusCode.BadRequest, RefusedText);
        var ownerAfter = await factory.CredentialStateAsync(organization.OwnerId);
        var goneAfter = await factory.CredentialStateAsync(gone.Id);
        ownerAfter.Fingerprint().ShouldBe(ownerBefore.Fingerprint());
        goneAfter.Fingerprint().ShouldBe(goneBefore.Fingerprint());
        (await factory.UserEventsAsync(organization.OwnerId)).ShouldBeEmpty();
        (await factory.UserEventsAsync(gone.Id)).Select(e => e.Event).ShouldBe(["Deactivated"]);
        (await owner.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC7_Stale_RoleDeactivateResetOwnChange_409_NothingWritten()
    {
        var organization = await factory.CreateOrganizationAsync("reset-stale");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(organization.OwnerEmail);
        var user = await factory.AddUserAsync(organization, Role.Sales, "stale");

        // each change moves the version the first Owner read
        var staleVersion = await owner.UserVersionAsync(user.Id);
        (await second.ChangeRoleAsync(user.Id, "Viewer", staleVersion)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await AssertConflictAsync(owner, user.Id, staleVersion);

        var latest = await owner.UserVersionAsync(user.Id);
        (await second.ResetPasswordAsync(user.Id, latest, Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await AssertConflictAsync(owner, user.Id, latest);

        var restricted = await factory.SignedInClientAsync(user.Email, Temporary);
        var beforeOwn = await owner.UserVersionAsync(user.Id);
        (await restricted.ChangePasswordAsync(Temporary, Own)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await AssertConflictAsync(owner, user.Id, beforeOwn);

        var current = await owner.UserVersionAsync(user.Id);
        (await second.DeactivateAsync(user.Id, current)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await AssertConflictAsync(owner, user.Id, current);

        (await factory.UserEventsAsync(user.Id)).Select(e => e.Event)
            .ShouldBe(["RoleChanged", "PasswordReset", "InitialPasswordSet", "Deactivated"]);
    }

    [Fact]
    public async Task R2_ShortPasswordWithStaleVersion_400First_NothingWritten()
    {
        var organization = await factory.CreateOrganizationAsync("reset-order");
        var user = await factory.AddUserAsync(organization, Role.Sales, "order");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = await factory.CredentialStateAsync(user.Id);

        var response = await owner.ResetPasswordAsync(user.Id, before.AccessVersion + 5, "kisa");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await factory.CredentialStateAsync(user.Id)).Fingerprint().ShouldBe(before.Fingerprint());
    }

    private async Task AssertConflictAsync(HttpClient owner, Guid id, int staleVersion)
    {
        var before = await factory.CredentialStateAsync(id);
        var eventsBefore = (await factory.UserEventsAsync(id)).Count;

        var response = await owner.ResetPasswordAsync(id, staleVersion, "baska-gecici-12");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict);
        var after = await factory.CredentialStateAsync(id);
        after.Fingerprint().ShouldBe(before.Fingerprint());
        (await factory.UserEventsAsync(id)).Count.ShouldBe(eventsBefore);
    }
}
