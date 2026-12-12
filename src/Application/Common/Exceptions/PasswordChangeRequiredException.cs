namespace CompanyScorecard.Application.Common.Exceptions;

/// <summary>
/// A restricted session (spec 0017, requirement 6) asked for a request outside the allow-list → 403 with
/// <c>code: "PASSWORD_CHANGE_REQUIRED"</c> and no data.
/// </summary>
public sealed class PasswordChangeRequiredException : Exception
{
    public PasswordChangeRequiredException()
    {
    }

    public PasswordChangeRequiredException(string message)
        : base(message)
    {
    }

    public PasswordChangeRequiredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
