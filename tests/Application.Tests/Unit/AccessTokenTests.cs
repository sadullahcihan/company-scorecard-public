using System.Security.Claims;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.WebAPI.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class AccessTokenTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AC3_AccessToken_ExpiresFifteenMinutesAfterIssue_AndCarriesOrganizationAndRole()
    {
        var user = new User { Id = Guid.NewGuid(), OrganizationId = Guid.NewGuid(), Role = Role.Viewer, Email = "ayse@boreas.com.tr" };
        var factory = new JwtAccessTokenFactory(new JwtTokenSettings(new string('k', 48)), new FakeTimeProvider(_now));

        var result = factory.Create(user);

        result.ExpiresAt.ShouldBe(_now.AddMinutes(15));
        var token = new JsonWebToken(result.Token);
        token.ValidTo.ShouldBe(_now.AddMinutes(15).UtcDateTime);
        token.GetClaim(ScorecardClaimTypes.OrganizationId).Value.ShouldBe(user.OrganizationId.ToString());
        token.GetClaim(ClaimTypes.Role).Value.ShouldBe("Viewer");
        token.GetClaim(ScorecardClaimTypes.AccessVersion).Value.ShouldBe("1");
        token.GetClaim(ClaimTypes.NameIdentifier).Value.ShouldBe(user.Id.ToString());
        result.Token.ShouldNotContain(user.Email);
    }

    [Fact]
    public void AC4_CurrentUser_ComesOnlyFromTokenClaims()
    {
        var userId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();

        var user = new HttpContextCurrentUser(Accessor(
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ScorecardClaimTypes.OrganizationId, organizationId.ToString()),
            new Claim(ScorecardClaimTypes.AccessVersion, "7"),
            new Claim(ClaimTypes.Role, "Owner")));

        user.IsAuthenticated.ShouldBeTrue();
        user.AccessVersion.ShouldBe(7);
        user.UserId.ShouldBe(userId);
        user.OrganizationId.ShouldBe(organizationId);
        user.Role.ShouldBe(Role.Owner);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AC4_TokenWithoutOrganizationOrRole_IsNoUser(bool withOrganization, bool withRole)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) };
        if (withOrganization)
        {
            claims.Add(new Claim(ScorecardClaimTypes.OrganizationId, Guid.NewGuid().ToString()));
        }

        if (withRole)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Owner"));
        }

        var user = new HttpContextCurrentUser(Accessor([.. claims]));

        user.IsAuthenticated.ShouldBeFalse();
        user.OrganizationId.ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("-1")]
    public void AC8_TokenWithoutAValidAccessVersion_IsNoUser(string? accessVersion)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ScorecardClaimTypes.OrganizationId, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, "Owner"),
        };
        if (accessVersion is not null)
        {
            claims.Add(new Claim(ScorecardClaimTypes.AccessVersion, accessVersion));
        }

        var user = new HttpContextCurrentUser(Accessor([.. claims]));

        user.IsAuthenticated.ShouldBeFalse();
        user.AccessVersion.ShouldBeNull();
    }

    [Fact]
    public void UnknownRoleClaim_IsNoUser()
    {
        var user = new HttpContextCurrentUser(Accessor(
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ScorecardClaimTypes.OrganizationId, Guid.NewGuid().ToString()),
            new Claim(ScorecardClaimTypes.AccessVersion, "1"),
            new Claim(ClaimTypes.Role, "Admin")));

        user.IsAuthenticated.ShouldBeFalse();
    }

    private static HttpContextAccessor Accessor(params Claim[] claims) => new()
    {
        HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")) },
    };
}
