using System.Security.Cryptography;
using System.Text;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Auth.Constants;
using CompanyScorecard.Application.Features.Auth.Rules;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.WebAPI.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class AuthBusinessRulesTests
{
    private const string Password = "dogru-sifre-123";
    private readonly CountingHasher _hasher = new(new IdentityPasswordCredentialHasher());
    private readonly AuthBusinessRules _rules;

    public AuthBusinessRulesTests()
    {
        _rules = new AuthBusinessRules(_hasher);
    }

    [Fact]
    public void AC2_UnknownUserAndWrongPassword_FailWithTheSameMessage()
    {
        var unknown = Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(null, Password));
        var wrongPassword = Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(CreateUser(), "yanlis-sifre-123"));

        unknown.Message.ShouldBe(AuthMessages.InvalidCredentials);
        wrongPassword.Message.ShouldBe(unknown.Message);
    }

    [Fact]
    public void CorrectPassword_Passes()
    {
        _rules.UserShouldExistAndPasswordShouldMatch(CreateUser(), Password).ShouldBe(PasswordCheck.Success);
    }

    [Fact]
    public void CB5_UnknownEmail_RunsExactlyOneVerification_AtCurrentParameters()
    {
        _hasher.Verified.Clear();

        Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(null, Password));

        _hasher.Verified.Count.ShouldBe(1);
        var info = PasswordCredentialFormat.Describe(_hasher.Verified[0]);
        info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3);
        info.IterationCount.ShouldBe(PasswordHashing.CurrentIterationCount);
    }

    // Spec 0017 AC-11 (replaces spec 0013 CB-3/CB-5 legacy cases): a legacy credential never signs in, with the right password too,
    // and costs exactly the one dummy verification at the current parameters that an unknown address costs.
    [Fact]
    public void AC11_LegacyRightPassword_FailsWithTheSameMessage_OneVerificationAtCurrentParameters()
    {
        var unknown = Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(null, Password));
        _hasher.Verified.Clear();

        var legacyRight = Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(CreateLegacyUser(), Password));

        legacyRight.Message.ShouldBe(unknown.Message);
        _hasher.Verified.Count.ShouldBe(1);
        _hasher.Verified[0].ShouldBeSameAs(_hasher.Dummy);
    }

    [Fact]
    public void AC11_WrongPassword_OneVerificationForEveryone()
    {
        // A stored lower-cost V3 credential is verified at its own cost (spec 0013 CB-3 keeps it); everything else at the current one.
        var cases = new (User? User, int Iterations)[]
        {
            (null, PasswordHashing.CurrentIterationCount),
            (CreateUser(), PasswordHashing.CurrentIterationCount),
            (CreateLegacyUser(), PasswordHashing.CurrentIterationCount),
            (CreateUserAt(100_000), 100_000),
        };

        foreach (var (user, iterations) in cases)
        {
            _hasher.Verified.Clear();

            Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(user, "yanlis-sifre-123"));

            _hasher.Verified.Count.ShouldBe(1);
            var info = PasswordCredentialFormat.Describe(_hasher.Verified[0]);
            info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3);
            info.IterationCount.ShouldBe(iterations);
        }
    }

    [Fact]
    public void AC11_V3At100k_RightPassword_ReportsUpgradeNeeded()
    {
        _rules.UserShouldExistAndPasswordShouldMatch(CreateUserAt(100_000), Password).ShouldBe(PasswordCheck.SuccessUpgradeNeeded);
    }

    [Fact]
    public void AC6_Deactivated_OneVerify_NoUpgrade()
    {
        // Right password, deactivated account: the same failure as a wrong password, after exactly one verification, and the rule
        // never reports an upgrade, so the sign-in handler writes nothing for that user (spec 0012, plan R7).
        var wrongPassword = Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(CreateUser(), "yanlis-sifre-123"));
        _hasher.Verified.Clear();

        // A lower-cost credential would report an upgrade if the account were active.
        var lowerCost = CreateUserAt(100_000);
        lowerCost.Status = UserStatus.Deactivated;
        var deactivated = Should.Throw<AuthenticationFailedException>(() => _rules.UserShouldExistAndPasswordShouldMatch(lowerCost, Password));

        deactivated.Message.ShouldBe(wrongPassword.Message);
        _hasher.Verified.Count.ShouldBe(1);
    }

    private User CreateUser()
    {
        var credential = _hasher.Create(Password);
        return new User { Id = Guid.NewGuid(), Email = "selim@boreas.com.tr", Role = Role.Owner, PasswordHash = credential.Hash, PasswordSalt = credential.Salt };
    }

    // The removed spec 0005 shape, written as raw bytes: one HMAC-SHA512 pass, the 128-byte key in the salt column.
    private static User CreateLegacyUser()
    {
        var key = RandomNumberGenerator.GetBytes(128);
        var hash = HMACSHA512.HashData(key, Encoding.UTF8.GetBytes(Password));
        return new User { Id = Guid.NewGuid(), Email = "selim@boreas.com.tr", Role = Role.Owner, PasswordHash = hash, PasswordSalt = key };
    }

    private static User CreateUserAt(int iterations)
    {
        var hasher = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
            IterationCount = iterations,
        }));
        var hash = Convert.FromBase64String(hasher.HashPassword(new User(), Password));
        return new User { Id = Guid.NewGuid(), Email = "selim@boreas.com.tr", Role = Role.Owner, PasswordHash = hash, PasswordSalt = [] };
    }

    /// <summary>The real hasher, recording every verified credential (CB-5 counts them).</summary>
    private sealed class CountingHasher(IPasswordCredentialHasher inner) : IPasswordCredentialHasher
    {
        public List<PasswordCredential> Verified { get; } = [];

        public PasswordCredential Dummy => inner.Dummy;

        public PasswordCredential Create(string password) => inner.Create(password);

        public PasswordCheck Verify(PasswordCredential stored, string password)
        {
            Verified.Add(stored);
            return inner.Verify(stored, password);
        }
    }
}
