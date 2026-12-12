namespace CompanyScorecard.Application.Common.Exceptions;

/// <summary>
/// The address key is locked after repeated failed attempts (spec 0017, requirements 4 and 9) → 429 with <c>code: "SIGN_IN_LOCKED"</c>.
/// The body is the same for every address — unknown, active or deactivated — and says nothing about remaining attempts or time.
/// </summary>
public sealed class SignInLockedException : Exception
{
    public SignInLockedException()
    {
    }

    public SignInLockedException(string message)
        : base(message)
    {
    }

    public SignInLockedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
