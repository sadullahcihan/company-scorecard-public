using System.Buffers.Binary;

namespace CompanyScorecard.Application.Services.Passwords;

public enum PasswordCredentialKind
{
    /// <summary>
    /// Not a credential this application accepts: anything with a non-empty salt column (the removed legacy format of spec 0005,
    /// or a new hash with an old salt) and any malformed hash (spec 0017, requirement 13).
    /// </summary>
    Unrecognised = 0,

    /// <summary>ASP.NET Core Identity V3 bytes in the hash column, empty salt.</summary>
    IdentityV3 = 1,
}

/// <summary>What a stored credential decodes to; the V3 fields are zero for the other kinds.</summary>
public sealed record PasswordCredentialInfo(PasswordCredentialKind Kind, int Prf, int IterationCount, int SaltLength, int KeyLength);

/// <summary>Recognises a stored credential by its shape. Pure: no secret is read, nothing throws.</summary>
public static class PasswordCredentialFormat
{
    public const byte IdentityV3Marker = 0x01;
    private const int V3HeaderLength = 13;

    public static PasswordCredentialInfo Describe(PasswordCredential credential)
    {
        var hash = credential.Hash;
        var salt = credential.Salt;

        // Only an empty salt column can be current; the salt of a V3 credential is inside the hash bytes.
        return salt.Length == 0 ? DescribeIdentityV3(hash) : _unrecognised;
    }

    private static readonly PasswordCredentialInfo _unrecognised = new(PasswordCredentialKind.Unrecognised, 0, 0, 0, 0);

    private static PasswordCredentialInfo DescribeIdentityV3(byte[] hash)
    {
        if (hash.Length <= V3HeaderLength || hash[0] != IdentityV3Marker)
        {
            return _unrecognised;
        }

        var prf = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(1, 4));
        var iterations = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(5, 4));
        var saltLength = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(9, 4));
        if (iterations <= 0 || saltLength != PasswordHashing.SaltLength || hash.Length - V3HeaderLength - saltLength != PasswordHashing.KeyLength)
        {
            // Only the shape this application writes is recognised; a truncated key or a foreign salt/key size fails.
            return _unrecognised;
        }

        var keyLength = hash.Length - V3HeaderLength - saltLength;
        return new PasswordCredentialInfo(PasswordCredentialKind.IdentityV3, prf, iterations, saltLength, keyLength);
    }
}
