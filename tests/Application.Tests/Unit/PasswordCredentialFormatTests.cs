using System.Buffers.Binary;
using CompanyScorecard.Application.Services.Passwords;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class PasswordCredentialFormatTests
{
    private static byte[] V3(int prf, int iterations, int saltLength, int keyLength)
    {
        var bytes = new byte[13 + saltLength + keyLength];
        bytes[0] = 0x01;
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1, 4), prf);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(5, 4), iterations);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(9, 4), saltLength);
        bytes.AsSpan(13).Fill(0x5A);
        return bytes;
    }

    [Fact]
    public void CB1_Describe_CurrentCredential_DecodesMarkerPrfIterationsSaltAndKey()
    {
        var info = PasswordCredentialFormat.Describe(new PasswordCredential(V3(2, 220_000, 16, 32), []));

        info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3);
        info.Prf.ShouldBe(PasswordHashing.HmacSha512PrfId);
        info.IterationCount.ShouldBe(220_000);
        info.SaltLength.ShouldBe(16);
        info.KeyLength.ShouldBe(32);
    }

    // Spec 0017 AC-11 (replaces CB1_Describe_LegacyCredential_IsLegacy): the legacy shape now describes as unrecognised.
    [Fact]
    public void AC11_Describe_LegacyShape_IsUnrecognised()
    {
        var info = PasswordCredentialFormat.Describe(new PasswordCredential(new byte[64], new byte[128]));

        info.Kind.ShouldBe(PasswordCredentialKind.Unrecognised);
    }

    [Fact]
    public void CB1_Describe_NewHashWithOldSalt_IsUnrecognised()
    {
        var info = PasswordCredentialFormat.Describe(new PasswordCredential(V3(2, 220_000, 16, 32), new byte[128]));

        info.Kind.ShouldBe(PasswordCredentialKind.Unrecognised);
    }

    [Fact]
    public void CB1_Describe_LegacyHashWithEmptySalt_IsUnrecognised()
    {
        var info = PasswordCredentialFormat.Describe(new PasswordCredential(new byte[64], []));

        info.Kind.ShouldBe(PasswordCredentialKind.Unrecognised);
    }

    [Fact]
    public void CB1_Describe_Empty_IsUnrecognised()
    {
        PasswordCredentialFormat.Describe(new PasswordCredential([], [])).Kind.ShouldBe(PasswordCredentialKind.Unrecognised);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(30)]
    public void CB1_Describe_TruncatedCurrentCredential_IsUnrecognised(int length)
    {
        var truncated = V3(2, 220_000, 16, 32).AsSpan(0, length).ToArray();

        PasswordCredentialFormat.Describe(new PasswordCredential(truncated, [])).Kind.ShouldBe(PasswordCredentialKind.Unrecognised);
    }

    [Fact]
    public void CB1_Describe_WrongMarker_IsUnrecognised()
    {
        var bytes = V3(2, 220_000, 16, 32);
        bytes[0] = 0x00;

        PasswordCredentialFormat.Describe(new PasswordCredential(bytes, [])).Kind.ShouldBe(PasswordCredentialKind.Unrecognised);
    }

    [Fact]
    public void CB1_Describe_SaltLengthLargerThanTheCredential_IsUnrecognised()
    {
        var bytes = V3(2, 220_000, 16, 32);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(9, 4), int.MaxValue);

        PasswordCredentialFormat.Describe(new PasswordCredential(bytes, [])).Kind.ShouldBe(PasswordCredentialKind.Unrecognised);
    }
}
