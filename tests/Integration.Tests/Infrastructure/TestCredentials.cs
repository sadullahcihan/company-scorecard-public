using CompanyScorecard.Application.Services.Passwords;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>
/// The only way a test creates a stored password credential (spec 0013, CB-1; <c>TestCredentialRulesTests</c> enforces it).
/// <see cref="Current"/> is what every fixture user gets; <see cref="V3At"/> exists to prove the lower-cost upgrade path (CB-3).
/// No helper writes the legacy format of spec 0005 any more (spec 0017, requirement 13).
/// </summary>
public static class TestCredentials
{
    /// <summary>A credential created by the app's own hasher: current parameters, its own random salt.</summary>
    public static PasswordCredential Current(ScorecardApiFactory factory, string password) => factory.Hasher.Create(password);

    /// <summary>An Identity V3 credential at a chosen cost, e.g. 100,000 iterations (CB-3).</summary>
    public static PasswordCredential V3At(string password, int iterations)
    {
        var hasher = new PasswordHasher<CompanyScorecard.Domain.Entities.User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
            IterationCount = iterations,
        }));
        return new PasswordCredential(Convert.FromBase64String(hasher.HashPassword(new CompanyScorecard.Domain.Entities.User(), password)), []);
    }
}
