namespace CompanyScorecard.Application.Common.Exceptions;

/// <summary>Who the caller is could not be established (bad credentials, no valid session) → 401.</summary>
public sealed class AuthenticationFailedException : Exception
{
    public AuthenticationFailedException()
    {
    }

    public AuthenticationFailedException(string message)
        : base(message)
    {
    }

    public AuthenticationFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
