using System.Security.Cryptography;
using System.Text;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.WebAPI.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class PasswordCredentialHasherTests
{
    private const string Password = "dogru-sifre-123";
    private static readonly IdentityPasswordCredentialHasher _hasher = new();

    // The test-side writer of an older-cost V3 credential (CB-3): Identity's own hasher at a lower cost.
    private static PasswordCredential V3At(string password, int iterations) =>
        new(Convert.FromBase64String(new PasswordHasher<CompanyScorecard.Domain.Entities.User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
            IterationCount = iterations,
        })).HashPassword(new CompanyScorecard.Domain.Entities.User(), password)), []);

    // The removed spec 0005 shape, written as raw bytes: one HMAC-SHA512 pass, the 128-byte key in the salt column.
    private static PasswordCredential LegacyOf(string password)
    {
        var key = RandomNumberGenerator.GetBytes(128);
        return new PasswordCredential(HMACSHA512.HashData(key, Encoding.UTF8.GetBytes(password)), key);
    }

    [Fact]
    public void CB1_Create_DecodesToV3_HmacSha512_CurrentIterations_16ByteSalt_32ByteKey()
    {
        var credential = _hasher.Create(Password);

        credential.Hash.Length.ShouldBe(61);
        credential.Hash[0].ShouldBe((byte)0x01);
        credential.Salt.ShouldBeEmpty();
        var info = PasswordCredentialFormat.Describe(credential);
        info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3);
        info.Prf.ShouldBe(PasswordHashing.HmacSha512PrfId);
        info.IterationCount.ShouldBe(PasswordHashing.CurrentIterationCount);
        info.SaltLength.ShouldBe(16);
        info.KeyLength.ShouldBe(32);
    }

    [Fact]
    public void CB1_SamePasswordTwice_GivesDifferentCredentials()
    {
        var first = _hasher.Create(Password);
        var second = _hasher.Create(Password);

        first.Hash.ShouldNotBe(second.Hash);
        first.Hash.AsSpan(13, 16).SequenceEqual(second.Hash.AsSpan(13, 16)).ShouldBeFalse();
    }

    [Fact]
    public void CB1_CurrentIterationCount_IsTheOwnerDecidedValue()
    {
        PasswordHashing.CurrentIterationCount.ShouldBe(220_000);
    }

    [Fact]
    public void CB2_RightPassword_Verifies()
    {
        _hasher.Verify(_hasher.Create(Password), Password).ShouldBe(PasswordCheck.Success);
    }

    [Theory]
    [InlineData("dogru-sifre-124")]
    [InlineData("")]
    [InlineData("dogru-sifre-123 ")]
    [InlineData("Dogru-sifre-123")]
    public void CB2_WrongPassword_Fails(string attempt)
    {
        _hasher.Verify(_hasher.Create(Password), attempt).ShouldBe(PasswordCheck.Failed);
        _hasher.Verify(LegacyOf(Password), attempt).ShouldBe(PasswordCheck.Failed);
    }

    // Spec 0017 AC-11: the legacy rows of these two theories are gone (a legacy credential never verifies, see below).
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CB2_StoredKeyAlteredInFirstOrLastByte_Fails(int index)
    {
        var stored = _hasher.Create(Password);
        var position = index >= 0 ? 13 + 16 : stored.Hash.Length - 1;
        var altered = (byte[])stored.Hash.Clone();
        altered[position] ^= 0x01;

        _hasher.Verify(new PasswordCredential(altered, stored.Salt), Password).ShouldBe(PasswordCheck.Failed);
        // the unaltered one still verifies, so the failure is the alteration
        _hasher.Verify(stored, Password).ShouldNotBe(PasswordCheck.Failed);
    }

    [Fact]
    public void CB2_StoredSaltAltered_Fails()
    {
        var stored = _hasher.Create(Password);
        var hash = (byte[])stored.Hash.Clone();
        hash[13] ^= 0x01; // first byte of the V3 embedded salt

        _hasher.Verify(new PasswordCredential(hash, stored.Salt), Password).ShouldBe(PasswordCheck.Failed);
    }

    // Spec 0017 AC-11 (replaces CB2_LegacyRightPassword_IsSuccessUpgradeNeeded): the right password never verifies a legacy credential.
    [Fact]
    public void AC11_LegacyRightPassword_Fails()
    {
        _hasher.Verify(LegacyOf(Password), Password).ShouldBe(PasswordCheck.Failed);
    }

    [Fact]
    public void CB2_UnrecognisedCredential_FailsWithoutThrowing()
    {
        var current = _hasher.Create(Password);
        var badPrf = (byte[])current.Hash.Clone();
        badPrf[4] = 0x7F;

        var cases = new[]
        {
            new PasswordCredential([], []),
            new PasswordCredential([0x01], []),
            new PasswordCredential(current.Hash, new byte[128]),           // a new hash with an old salt
            new PasswordCredential(new byte[64], []),                       // a legacy-sized hash with no salt
            new PasswordCredential(current.Hash.AsSpan(0, 30).ToArray(), []), // truncated
            new PasswordCredential(badPrf, []),                             // a PRF Identity does not know
            new PasswordCredential(RandomNumberGenerator.GetBytes(61), []),
        };

        foreach (var credential in cases)
        {
            Should.NotThrow(() => _hasher.Verify(credential, Password).ShouldBe(PasswordCheck.Failed));
        }
    }

    [Fact]
    public void CB3_V3At100000Iterations_IsSuccessUpgradeNeeded()
    {
        var stored = V3At(Password, 100_000);

        PasswordCredentialFormat.Describe(stored).IterationCount.ShouldBe(100_000);
        _hasher.Verify(stored, Password).ShouldBe(PasswordCheck.SuccessUpgradeNeeded);
        _hasher.Verify(stored, "yanlis-sifre-123").ShouldBe(PasswordCheck.Failed);
    }

    [Fact]
    public void CB3_V3AtCurrentParameters_IsSuccess()
    {
        _hasher.Verify(V3At(Password, PasswordHashing.CurrentIterationCount), Password).ShouldBe(PasswordCheck.Success);
    }

    [Fact]
    public void CB5_Dummy_IsCreatedOnce_AtCurrentParameters()
    {
        var dummy = _hasher.Dummy;

        ReferenceEquals(dummy, _hasher.Dummy).ShouldBeTrue();
        var info = PasswordCredentialFormat.Describe(dummy);
        info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3);
        info.IterationCount.ShouldBe(PasswordHashing.CurrentIterationCount);
    }

    [Fact]
    public void CB5_Dummy_IsCreatedAtConstruction_FirstUnknownEmailVerificationPerformsNoCreate()
    {
        var hasher = new IdentityPasswordCredentialHasher();
        var createdAtConstruction = hasher.CreateCount;

        hasher.Verify(hasher.Dummy, "any-password").ShouldBe(PasswordCheck.Failed);

        createdAtConstruction.ShouldBe(1, "the dummy is made in the constructor");
        hasher.CreateCount.ShouldBe(createdAtConstruction, "verifying the dummy creates nothing");
    }
}
