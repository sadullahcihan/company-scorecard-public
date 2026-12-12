namespace CompanyScorecard.Application.Services.Passwords;

/// <summary>
/// Creates and verifies password credentials. Implemented in WebAPI (it wraps ASP.NET Core Identity's
/// <c>PasswordHasher</c>, which Application may not reference — architecture Rule 2).
/// </summary>
public interface IPasswordCredentialHasher
{
    /// <summary>A new credential at the current parameters with its own random salt.</summary>
    PasswordCredential Create(string password);

    /// <summary>Verifies in fixed time. Never throws for an unrecognised or malformed credential — that fails.</summary>
    PasswordCheck Verify(PasswordCredential stored, string password);

    /// <summary>A credential of an unknown random password at the current parameters, created once; for the unknown-e-mail path (CB-5).</summary>
    PasswordCredential Dummy { get; }
}
