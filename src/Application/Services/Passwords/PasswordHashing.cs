namespace CompanyScorecard.Application.Services.Passwords;

/// <summary>
/// The one place the current password-hashing parameters live (spec 0013, CB-1): sign-in, the dummy
/// check, the Development seeder and the test fixtures all read these values.
/// </summary>
public static class PasswordHashing
{
    /// <summary>PBKDF2-HMAC-SHA512 iterations — OWASP Password Storage Cheat Sheet, checked 2026-12-08.</summary>
    public const int CurrentIterationCount = 220_000;

    /// <summary>ASP.NET Core Identity V3 pseudo-random function id for HMAC-SHA512 (KeyDerivationPrf.HMACSHA512).</summary>
    public const int HmacSha512PrfId = 2;

    /// <summary>128-bit random salt.</summary>
    public const int SaltLength = 16;

    /// <summary>256-bit derived key.</summary>
    public const int KeyLength = 32;
}
