namespace CompanyScorecard.Domain.Enums;

/// <summary>What an event log entry about a user records (BR-14, spec 0012 requirement 11).</summary>
public enum UserEventType
{
    Added = 1,
    RoleChanged = 2,
    Deactivated = 3,
    Reactivated = 4,

    /// <summary>The user changed their own password on Hesabım (spec 0017, requirement 15).</summary>
    PasswordChanged = 5,

    /// <summary>The user replaced the Owner's initial password at the first sign-in (spec 0017, requirement 15).</summary>
    InitialPasswordSet = 6,

    /// <summary>An Owner set a temporary password for another user (spec 0019, requirement 10).</summary>
    PasswordReset = 7,
}
