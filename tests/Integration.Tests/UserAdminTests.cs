using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0012 AC-2…AC-6 at the API: add, role change, deactivate and reactivate, on a fresh organization each.</summary>
[Trait("Category", "Integration")]
public class UserAdminTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC2_Add_CreatesActiveUserInCallersOrg_SignsIn_WithRoleRights()
    {
        var organization = await factory.CreateOrganizationAsync("add");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.AddUserAsync("  Mert  Kaya ", "  Mert.Kaya@Boreas.Example ", "Viewer");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        var id = body.GetProperty("changedUserId").GetGuid();
        var row = body.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == id);
        row.GetProperty("fullName").GetString().ShouldBe("Mert  Kaya");
        row.GetProperty("email").GetString().ShouldBe("Mert.Kaya@Boreas.Example");
        row.GetProperty("role").GetString().ShouldBe("Viewer");
        row.GetProperty("status").GetString().ShouldBe("Active");
        row.GetProperty("version").GetInt32().ShouldBe(1);
        body.GetProperty("count").GetInt32().ShouldBe(5);

        var stored = await factory.UserRowAsync(id);
        stored.OrganizationId.ShouldBe(organization.Id);
        stored.Status.ShouldBe(UserStatus.Active);

        // Signs in at once with that e-mail and password. Spec 0017 (supersedes 0012 AC-2 in part): the first session is restricted until the
        // initial password is replaced; after the change it gets exactly the Viewer rights: a write is 403.
        var viewer = await factory.SignedInClientAsync("Mert.Kaya@Boreas.Example", UserAdminApi.NewUserPassword);
        (await viewer.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ForcedPasswordChangeTests.ShouldBeRestrictedAsync(await viewer.GetAsync("/api/quotes", Ct), "restricted before the change");
        await viewer.UseReplacementTokenAsync(await viewer.ChangePasswordAsync(UserAdminApi.NewUserPassword, "mertin kendi şifresi"));
        (await viewer.GetAsync("/api/quotes", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await viewer.PostQuoteAsync(factory, organization.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AC2_NewSalesUser_CanCreateAQuote()
    {
        var organization = await factory.CreateOrganizationAsync("add-sales");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        (await owner.AddUserAsync("Satış Kişisi", "satis@yeni.example", "Sales")).StatusCode.ShouldBe(HttpStatusCode.Created);

        var sales = await factory.SignedInClientAsync("satis@yeni.example", UserAdminApi.NewUserPassword);

        // Spec 0017: the initial password is replaced first; then the Sales rights hold.
        await ForcedPasswordChangeTests.ShouldBeRestrictedAsync(await sales.PostQuoteAsync(factory, organization.CustomerId), "restricted before the change");
        await sales.UseReplacementTokenAsync(await sales.ChangePasswordAsync(UserAdminApi.NewUserPassword, "satışın kendi şifresi"));
        (await sales.PostQuoteAsync(factory, organization.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC2_StoredCredential_IsCurrentFormat()
    {
        var organization = await factory.CreateOrganizationAsync("add-format");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await (await owner.AddUserAsync("Format Kişisi", "format@yeni.example", "Finance")).ChangedUserIdAsync();

        var stored = await factory.UserRowAsync(id);

        var info = PasswordCredentialFormat.Describe(new PasswordCredential(stored.PasswordHash, stored.PasswordSalt));
        info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3);
        info.Prf.ShouldBe(PasswordHashing.HmacSha512PrfId);
        info.IterationCount.ShouldBe(PasswordHashing.CurrentIterationCount);
        factory.Services.GetRequiredService<IPasswordCredentialHasher>().Verify(new PasswordCredential(stored.PasswordHash, stored.PasswordSalt), UserAdminApi.NewUserPassword)
            .ShouldBe(PasswordCheck.Success);
    }

    [Theory]
    [InlineData("", "a@b.example", "Sales", "ilk-sifre-12345", "FullName")]
    [InlineData("   ", "a@b.example", "Sales", "ilk-sifre-12345", "FullName")]
    [InlineData("x", "a-b.example", "Sales", "ilk-sifre-12345", "Email")]
    [InlineData("x", "a b@b.example", "Sales", "ilk-sifre-12345", "Email")]
    [InlineData("x", "a@b", "Sales", "ilk-sifre-12345", "Email")]
    [InlineData("x", "a@b.example", null, "ilk-sifre-12345", "Role")]
    [InlineData("x", "a@b.example", "Admin", "ilk-sifre-12345", "Role")]
    [InlineData("x", "a@b.example", "Sales", "123456789", "Password")]
    public async Task AC3_Server_400_FieldNamed_NothingSaved(string? name, string? email, string? role, string? password, string field)
    {
        var organization = await factory.CreateOrganizationAsync("add-invalid");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.AddUserAsync(name, email, role, password);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync()).Keys.ShouldContain(field);
        (await factory.UserCountAsync(organization)).ShouldBe(4);
        (await factory.UserEventsOfAsync(organization)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC3_Boundaries_100_101_Name_320_321_Email_10_128_129_Password()
    {
        var organization = await factory.CreateOrganizationAsync("add-bounds");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var emailOf = (int length) => new string('a', length - $"@{suffix}.co".Length) + $"@{suffix}.co";

        (await owner.AddUserAsync(new string('n', 101), $"a1{suffix}@x.example", "Sales")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.AddUserAsync(new string('n', 100), $"a2{suffix}@x.example", "Sales")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await owner.AddUserAsync("Uzun", emailOf(321), "Sales")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.AddUserAsync("Uzun", emailOf(320), "Sales")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await owner.AddUserAsync("Şifre", $"a3{suffix}@x.example", "Sales", new string('p', 129))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.AddUserAsync("Şifre", $"a4{suffix}@x.example", "Sales", new string('p', 128))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await owner.AddUserAsync("Şifre", $"a5{suffix}@x.example", "Sales", " 12345678 ")).StatusCode.ShouldBe(HttpStatusCode.Created);

        // The password keeps its surrounding spaces: only the exact text signs in.
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { email = $"a5{suffix}@x.example", password = "12345678" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/auth/login", new { email = $"a5{suffix}@x.example", password = " 12345678 " }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC4_EmailTaken_SameOtherOrgDeactivatedCaseVariant_SameRefusal_NoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("add-taken");
        var other = await factory.CreateOrganizationAsync("add-taken-other");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var existing = await factory.AddNamedUserAsync(organization, Role.Sales, "Mevcut Kişi");
        var existingId = await factory.UserIdAsync(existing);
        (await owner.DeactivateAsync(existingId, await owner.UserVersionAsync(existingId))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var attempts = new[]
        {
            organization.SalesEmail, // same organization, active
            existing, // same organization, deactivated
            other.SalesEmail, // another organization
            organization.SalesEmail.ToUpperInvariant(), // letter case
            "  " + organization.SalesEmail + "  ", // spaces
        };
        var refusals = new List<string>();
        foreach (var email in attempts)
        {
            var response = await owner.AddUserAsync("Yeni Kişi", email, "Viewer");
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, email);
            var errors = await response.FieldErrorsAsync();
            errors["Email"].ShouldBe(["Bu e-posta adresi zaten kullanılıyor."]);
            refusals.Add(await response.Content.ReadAsStringAsync(Ct));
        }

        refusals.Distinct().Count().ShouldBe(1, "the refusal is the same text and shape whichever account holds the address");
        refusals[0].ShouldNotContain(other.Name);
        refusals[0].ShouldNotContain(organization.Name);
        (await factory.UserCountAsync(organization)).ShouldBe(5);
        (await factory.UserEventsOfAsync(organization)).Count.ShouldBe(1); // only the deactivation above
    }

    [Fact]
    public async Task AC5_RoleChange_OldToken401_NewSignInHasNewRights()
    {
        var organization = await factory.CreateOrganizationAsync("role");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        (await sales.PostQuoteAsync(factory, organization.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var response = await owner.ChangeRoleAsync(salesId, "Viewer", await owner.UserVersionAsync(salesId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var changed = (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == salesId);
        changed.GetProperty("role").GetString().ShouldBe("Viewer");
        changed.GetProperty("version").GetInt32().ShouldBe(2);
        await (await sales.PostQuoteAsync(factory, organization.CustomerId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        var viewer = await factory.SignedInAsync(organization.SalesEmail);
        (await viewer.PostQuoteAsync(factory, organization.CustomerId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AC5_ViewerToFinance_ExpenseWriteSucceedsAfterSigningInAgain()
    {
        var organization = await factory.StartAsync("role-finance");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var viewerId = await factory.UserIdAsync(organization.ViewerEmail);
        var viewer = await factory.SignedInAsync(organization.ViewerEmail);
        var categoryId = await factory.CategoryIdAsync(organization);
        (await viewer.PostExpenseAsync(ExpenseTestData.Body(categoryId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await owner.ChangeRoleAsync(viewerId, "Finance", await owner.UserVersionAsync(viewerId))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var finance = await factory.SignedInAsync(organization.ViewerEmail);
        (await finance.PostExpenseAsync(ExpenseTestData.Body(categoryId))).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC5_DeactivatedUserRole_400_NoChange()
    {
        var organization = await factory.CreateOrganizationAsync("role-deactivated");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.FinanceEmail);
        (await owner.DeactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var version = await owner.UserVersionAsync(id);

        var response = await owner.ChangeRoleAsync(id, "Viewer", version);

        await response.ShouldBePlainProblemAsync(HttpStatusCode.BadRequest, "Pasif kullanıcının rolü değiştirilemez.");
        var row = await factory.UserRowAsync(id);
        row.Role.ShouldBe(Role.Finance);
        row.AccessVersion.ShouldBe(version);
        (await factory.UserEventsAsync(id)).Select(e => e.Event).ShouldBe(["Deactivated"]);
    }

    [Fact]
    public async Task AC5_SameRole_NoWriteNoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("role-same");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.SalesEmail);
        var version = await owner.UserVersionAsync(id);

        var response = await owner.ChangeRoleAsync(id, "Sales", version);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.UserVersionAsync(id)).ShouldBe(version);
        (await factory.UserEventsAsync(id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC6_Deactivate_OldToken401_OnMe()
    {
        var organization = await factory.CreateOrganizationAsync("deactivate");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var id = await factory.UserIdAsync(organization.FinanceEmail);

        var response = await owner.DeactivateAsync(id, await owner.UserVersionAsync(id));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == id);
        row.GetProperty("status").GetString().ShouldBe("Deactivated");
        await (await finance.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await finance.GetAsync("/api/expenses?period=year", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC6_DeactivatedSignIn_SameBodyAsWrongPassword()
    {
        var organization = await factory.CreateOrganizationAsync("deactivate-signin");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.ViewerEmail);
        var client = factory.CreateClient();
        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = organization.ViewerEmail, password = "yanlis-sifre-123" }, Ct);
        (await owner.DeactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var deactivated = await client.PostAsJsonAsync("/api/auth/login", new { email = organization.ViewerEmail, password = factory.OwnerPassword }, Ct);

        await deactivated.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await deactivated.Content.ReadAsStringAsync(Ct)).ShouldBe(await wrong.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task AC6_Reactivate_SamePasswordSignsIn_OldTokenStays401()
    {
        var organization = await factory.CreateOrganizationAsync("reactivate");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var id = await factory.UserIdAsync(organization.FinanceEmail);
        (await owner.DeactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await owner.ReactivateAsync(id, await owner.UserVersionAsync(id));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == id);
        row.GetProperty("status").GetString().ShouldBe("Active");
        row.GetProperty("role").GetString().ShouldBe("Finance");
        await (await finance.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        var again = await factory.SignedInAsync(organization.FinanceEmail);
        (await again.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC6_Responsible_KeptShownInFilter_CannotCreateQuote()
    {
        var organization = await factory.CreateOrganizationAsync("responsible");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var quote = await sales.CreateQuoteAsync(factory, organization.CustomerId, "Sorumlu Teklif");
        (await owner.DeactivateAsync(salesId, await owner.UserVersionAsync(salesId))).StatusCode.ShouldBe(HttpStatusCode.OK);

        // The deactivated user cannot create a quote, so never becomes responsible for a new one.
        await (await sales.PostQuoteAsync(factory, organization.CustomerId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        // Their quote keeps them as responsible and shows the name; the filter list still holds them.
        var detail = await owner.GetQuoteAsync(quote.GetProperty("id").GetGuid());
        detail.GetProperty("responsible").GetProperty("id").GetGuid().ShouldBe(salesId);
        detail.GetProperty("responsible").GetProperty("fullName").GetString().ShouldNotBeNullOrWhiteSpace();
        var responsibles = await (await owner.GetAsync("/api/quotes/responsibles", Ct)).ReadJsonAsync();
        responsibles.EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ShouldContain(salesId);
    }

    [Fact]
    public async Task AC6_NoOps_NoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("noops");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.ViewerEmail);
        var version = await owner.UserVersionAsync(id);

        (await owner.ReactivateAsync(id, version)).StatusCode.ShouldBe(HttpStatusCode.OK); // already active
        (await owner.DeactivateAsync(id, version)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var afterDeactivation = await owner.UserVersionAsync(id);
        (await owner.DeactivateAsync(id, afterDeactivation)).StatusCode.ShouldBe(HttpStatusCode.OK); // already deactivated

        (await owner.UserVersionAsync(id)).ShouldBe(afterDeactivation);
        (await factory.UserEventsAsync(id)).Select(e => e.Event).ShouldBe(["Deactivated"]);
    }
}
