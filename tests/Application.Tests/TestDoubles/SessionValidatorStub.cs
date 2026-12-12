using CompanyScorecard.Application.Services;

namespace CompanyScorecard.Application.Tests.TestDoubles;

/// <summary>A session check with a fixed answer; counts its calls so a test can show it ran (or did not).</summary>
public sealed class SessionValidatorStub(SessionCheck check) : ISessionValidator
{
    public static SessionValidatorStub Valid => new(SessionCheck.Current);

    public static SessionValidatorStub Ended => new(SessionCheck.Ended);

    /// <summary>A current session that must replace the initial password first (spec 0017).</summary>
    public static SessionValidatorStub Restricted => new(SessionCheck.PasswordChangeRequired);

    public int Calls { get; private set; }

    public Task<SessionCheck> CheckAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(check);
    }

    public async Task<bool> IsSessionCurrentAsync(CancellationToken cancellationToken) =>
        await CheckAsync(cancellationToken) != SessionCheck.Ended;
}
