using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Services;

/// <summary>No cache, by design: a cache would break "every request checked after the commit" (plan R2).</summary>
public sealed class SessionValidator(ICurrentUser currentUser, IUserRepository userRepository) : ISessionValidator
{
    public async Task<SessionCheck> CheckAsync(CancellationToken cancellationToken)
    {
        if (currentUser is not { UserId: { } userId, AccessVersion: { } tokenVersion })
        {
            return SessionCheck.Ended;
        }

        var state = await userRepository.GetSessionStateAsync(userId, cancellationToken);
        if (state is not { Status: UserStatus.Active } || state.AccessVersion != tokenVersion)
        {
            return SessionCheck.Ended;
        }

        return state.PasswordChangeRequired ? SessionCheck.PasswordChangeRequired : SessionCheck.Current;
    }

    public async Task<bool> IsSessionCurrentAsync(CancellationToken cancellationToken) =>
        await CheckAsync(cancellationToken) != SessionCheck.Ended;
}
