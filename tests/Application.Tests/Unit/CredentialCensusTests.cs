using System.Security.Cryptography;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Persistence.Seeding;
using CompanyScorecard.WebAPI.Security;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0017, requirement 14 and AC-12: the census counts every stored credential that is not in the current format.</summary>
[Trait("Category", "Unit")]
public class CredentialCensusTests
{
    private static readonly IdentityPasswordCredentialHasher _hasher = new();

    [Fact]
    public void AC12_CountsLegacyEmptyAndMalformed_NotCurrent()
    {
        var current = _hasher.Create("dogru-sifre-123");
        PasswordCredential[] credentials =
        [
            current,
            _hasher.Create("baska-sifre-456"),
            new(RandomNumberGenerator.GetBytes(64), RandomNumberGenerator.GetBytes(128)), // the removed legacy shape
            new([], []),
            new(current.Hash, new byte[128]),                                            // a new hash with an old salt
            new(current.Hash.AsSpan(0, 30).ToArray(), []),                               // truncated
        ];

        CredentialCensus.CountNonCurrent(credentials).ShouldBe(4);
    }

    [Fact]
    public void AC12_AllCurrent_Zero() =>
        CredentialCensus.CountNonCurrent([_hasher.Create("dogru-sifre-123")]).ShouldBe(0);
}
