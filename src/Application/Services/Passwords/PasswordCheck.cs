namespace CompanyScorecard.Application.Services.Passwords;

/// <summary>The result of verifying a password against a stored credential.</summary>
public enum PasswordCheck
{
    /// <summary>Wrong password, or a credential that is not recognised (the removed legacy format included).</summary>
    Failed = 0,

    /// <summary>Right password, credential already at the current parameters.</summary>
    Success = 1,

    /// <summary>Right password, but the credential is at a lower cost: store a new one (spec 0013 CB-3).</summary>
    SuccessUpgradeNeeded = 2,
}
