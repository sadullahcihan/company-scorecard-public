namespace CompanyScorecard.Domain.Enums;

/// <summary>Whether a user may sign in and use a session (spec 0012). Stored as its name.</summary>
public enum UserStatus
{
    Active = 1,
    Deactivated = 2,
}
