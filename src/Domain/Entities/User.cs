using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Entities;

public class User : Entity, ITenantOwned
{
    private string _email = string.Empty;

    public Guid OrganizationId { get; set; }

    /// <summary>
    /// Stored and compared exactly as entered: case-sensitive, byte-exact (owner's decision, spec 0005). Setting it also
    /// sets <see cref="EmailKey"/>, the key that decides whether two addresses are "the same" for a new account (spec 0012, requirement 4).
    /// </summary>
    public string Email
    {
        get => _email;
        set
        {
            _email = value;
            EmailKey = ToEmailKey(value);
        }
    }

    /// <summary>The e-mail trimmed and lower-cased with the invariant culture: unique across all organizations. Never shown, never sent.</summary>
    public string EmailKey { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public byte[] PasswordHash { get; set; } = [];

    public byte[] PasswordSalt { get; set; } = [];

    public Role Role { get; set; }

    public UserStatus Status { get; set; } = UserStatus.Active;

    /// <summary>
    /// Starts at 1; every change of role or status adds 1 (T-20). It is the <c>av</c> claim of the user's token, the
    /// <c>version</c> the user list sends, and the concurrency token of the row (spec 0012, plan R2/R3).
    /// </summary>
    public int AccessVersion { get; set; } = 1;

    /// <summary>
    /// A user added by the Owner must replace the initial password before anything else (spec 0017, requirement 6). While set, the
    /// session may only read its own identity, change the password and sign out. Existing users are not required (Q8).
    /// </summary>
    public bool PasswordChangeRequired { get; set; }

    /// <summary>Culture-invariant lower-casing of the trimmed address; Turkish dotted and dotless i are not folded.</summary>
    public static string ToEmailKey(string email) => email.Trim().ToLowerInvariant();
}
