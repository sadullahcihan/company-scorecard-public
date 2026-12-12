using System.Globalization;
using System.Security.Claims;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Entities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NArchitecture.Core.Security.Extensions;

namespace CompanyScorecard.WebAPI.Security;

/// <summary>
/// Issues the access token. Claims use the Core 2.0 ClaimExtensions; issuing is done here rather than
/// with the Core 2.0 JwtHelper, which reads DateTime.Now and needs the Core User/OperationClaim
/// entities — the clock must come from TimeProvider (docs/conventions.md).
/// </summary>
public sealed class JwtAccessTokenFactory(JwtTokenSettings settings, TimeProvider timeProvider) : IAccessTokenFactory
{
    private static readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    public AccessTokenResult Create(User user)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.Add(JwtTokenSettings.AccessTokenLifetime);

        var claims = new List<Claim>();
        claims.AddNameIdentifier(user.Id.ToString());
        claims.AddRole(user.Role.ToString());
        claims.Add(new Claim(ScorecardClaimTypes.OrganizationId, user.OrganizationId.ToString()));
        claims.Add(new Claim(ScorecardClaimTypes.AccessVersion, user.AccessVersion.ToString(CultureInfo.InvariantCulture)));
        claims.Add(new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)));

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtTokenSettings.Issuer,
            Audience = JwtTokenSettings.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = settings.SigningCredentials,
        });

        return new AccessTokenResult(token, expiresAt);
    }
}
