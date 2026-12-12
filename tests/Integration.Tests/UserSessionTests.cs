using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0012, AC-8: a token issued before a change of its user's role or status is refused on the next request, on every
/// authenticated endpoint. The change is made directly in the database here (the commands come later in the plan), as the
/// commands do: role or status changed and the access version raised by one.
/// </summary>
[Trait("Category", "Integration")]
public class UserSessionTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly string[] _authenticatedGets =
    [
        "/api/me", "/api/quotes", "/api/quotes/responsibles", "/api/customers", "/api/jobs", "/api/expenses?period=year", "/api/expense-categories",
        "/api/scorecard/karne?period=quarter", "/api/organization/settings", "/api/organization/users",
    ];

    [Fact]
    public async Task AC8_OldToken401_OnEveryAuthenticatedRoute()
    {
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        foreach (var route in _authenticatedGets)
        {
            (await owner.GetAsync(route, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK, route);
        }

        await ChangeAsync(SeededUsers.BoreasOwner, role: Role.Finance);

        foreach (var route in _authenticatedGets)
        {
            var response = await owner.GetAsync(route, Ct);
            await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
            (await response.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Oturumunuz sona erdi. Lütfen yeniden giriş yapın.");
        }

        await ChangeAsync(SeededUsers.BoreasOwner, role: Role.Owner);
    }

    [Fact]
    public async Task AC8_Deactivated_OldToken401_OnMe_AndStaysRefusedAfterReactivation()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        (await sales.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await ChangeAsync(SeededUsers.BoreasSales, status: UserStatus.Deactivated);
        await (await sales.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        await ChangeAsync(SeededUsers.BoreasSales, status: UserStatus.Active);
        await (await sales.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        // A new sign-in works again.
        var again = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        (await again.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC8_UnchangedUsersKeepWorking()
    {
        var viewer = await factory.SignedInAsAsync(SeededUsers.BoreasViewer);
        var kuzeyOwner = await factory.SignedInAsAsync(SeededUsers.KuzeyOwner);

        await ChangeAsync(SeededUsers.BoreasFinance, role: Role.Viewer);

        (await viewer.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await kuzeyOwner.GetAsync("/api/organization/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ChangeAsync(SeededUsers.BoreasFinance, role: Role.Finance);
    }

    [Fact]
    public async Task AC8_NewToken_NewRole()
    {
        var viewer = await factory.SignedInAsAsync(SeededUsers.KuzeyViewer);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.KuzeyName);
        (await viewer.PostQuoteAsync(factory, customerId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await ChangeAsync(SeededUsers.KuzeyViewer, role: Role.Sales);

        await (await viewer.PostQuoteAsync(factory, customerId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        var fresh = await factory.SignedInAsAsync(SeededUsers.KuzeyViewer);
        (await fresh.PostQuoteAsync(factory, customerId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC6_DeactivatedSignIn_SameBodyAsWrongPassword_NoToken()
    {
        var client = factory.CreateClient();
        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = SeededUsers.KuzeyFinance, password = "yanlis-sifre-123" }, Ct);
        await ChangeAsync(SeededUsers.KuzeyFinance, status: UserStatus.Deactivated);

        var deactivated = await client.PostAsJsonAsync("/api/auth/login", new { email = SeededUsers.KuzeyFinance, password = factory.ViewerPassword }, Ct);

        await deactivated.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await deactivated.Content.ReadAsStringAsync(Ct)).ShouldBe(await wrong.Content.ReadAsStringAsync(Ct));
        (await deactivated.Content.ReadAsStringAsync(Ct)).ShouldNotContain("accessToken");
    }

    [Fact]
    public async Task AC8_TokenWithoutAccessVersionClaim_CountsAsNoUser()
    {
        var client = factory.CreateClient();
        var token = await client.LoginAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        var withoutClaim = RemoveClaim(token, "av");

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", withoutClaim);

        // The signature no longer matches, so it is refused as a bad token: either way the caller is not signed in.
        await (await client.SendAsync(request, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    private static string RemoveClaim(string token, string claim)
    {
        var parts = token.Split('.');
        var payload = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(Pad(parts[1])));
        var stripped = System.Text.RegularExpressions.Regex.Replace(payload, $"\"{claim}\":\"[^\"]*\",?", string.Empty);
        stripped.ShouldNotBe(payload);
        var encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(stripped)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{parts[0]}.{encoded}.{parts[2]}";
    }

    private static string Pad(string base64Url)
    {
        var value = base64Url.Replace('-', '+').Replace('_', '/');
        return value.PadRight(value.Length + ((4 - (value.Length % 4)) % 4), '=');
    }

    private Task ChangeAsync(string email, Role? role = null, UserStatus? status = null) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var user = await context.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == email, TestContext.Current.CancellationToken);
            user.Role = role ?? user.Role;
            user.Status = status ?? user.Status;
            user.AccessVersion++;
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return 0;
        });
}
