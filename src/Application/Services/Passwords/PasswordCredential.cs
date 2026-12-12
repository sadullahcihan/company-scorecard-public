namespace CompanyScorecard.Application.Services.Passwords;

/// <summary>What is stored for a user's password: the <c>Users.PasswordHash</c> and <c>Users.PasswordSalt</c> bytes.</summary>
/// <remarks>
/// A current credential is the raw ASP.NET Core Identity V3 bytes in <see cref="Hash"/> with an empty
/// <see cref="Salt"/>. A non-empty salt (the spec 0005 format) is no longer accepted (spec 0017, requirement 13).
/// </remarks>
public sealed record PasswordCredential(byte[] Hash, byte[] Salt);
