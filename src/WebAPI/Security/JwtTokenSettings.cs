using Microsoft.IdentityModel.Tokens;
using NArchitecture.Core.Security.Encryption;

namespace CompanyScorecard.WebAPI.Security;

/// <summary>Shared by token creation and validation so both always agree.</summary>
public sealed class JwtTokenSettings
{
    public const string Issuer = "company-scorecard";
    public const string Audience = "company-scorecard-spa";
    public static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);

    // HMAC-SHA256: the Core 2.0 SigningCredentialsHelper uses HS512, which needs a 64-byte key;
    // the documented key minimum is 32 characters.
    public const string Algorithm = SecurityAlgorithms.HmacSha256;

    public JwtTokenSettings(string signingKey)
    {
        SigningKey = SecurityKeyHelper.CreateSecurityKey(signingKey);
        SigningCredentials = new SigningCredentials(SigningKey, Algorithm);
    }

    public SecurityKey SigningKey { get; }

    public SigningCredentials SigningCredentials { get; }
}
