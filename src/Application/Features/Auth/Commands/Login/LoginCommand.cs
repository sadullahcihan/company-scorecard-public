using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Auth.Constants;
using CompanyScorecard.Application.Features.Auth.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Services.SignIn;
using CompanyScorecard.Domain.Entities;
using Microsoft.Extensions.Logging;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Auth.Commands.Login;

/// <summary>Sign-in with e-mail and password. The only anonymous request.</summary>
public sealed record LoginCommand(string Email, string Password) : IRequest<LoggedInResponse>, IAnonymousRequest
{
    // The password never appears in logs or exception messages.
    public override string ToString() => $"{nameof(LoginCommand)} {{ }}";
}

public sealed record LoggedInResponse(string AccessToken, DateTimeOffset ExpiresAt);

public sealed partial class LoginCommandHandler(
    IUserRepository userRepository,
    IAccessTokenFactory accessTokenFactory,
    AuthBusinessRules authBusinessRules,
    IPasswordCredentialHasher hasher,
    ISignInThrottle throttle,
    ILogger<LoginCommandHandler> logger) : IRequestHandler<LoginCommand, LoggedInResponse>
{
    public async Task<LoggedInResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        // Spec 0017, requirements 9–11: the lock is checked before anything about the address is read, so a locked attempt does the same
        // (no) work for an unknown and an existing address, and no password is verified during a lock.
        var reservation = await throttle.ReserveAsync(request.Email, cancellationToken)
            ?? throw new SignInLockedException(AuthMessages.SignInLocked);

        var user = await userRepository.FindByEmailForSignInAsync(request.Email, cancellationToken);
        PasswordCheck check;
        try
        {
            check = authBusinessRules.UserShouldExistAndPasswordShouldMatch(user, request.Password);
        }
        catch (AuthenticationFailedException)
        {
            // Recorded even if the caller has gone away: the attempt was made.
            var outcome = await throttle.RecordFailureAsync(reservation, CancellationToken.None);
            if (outcome == SignInFailureOutcome.LockedNow)
            {
                LogLocked(user?.Id.ToString() ?? "none");
            }

            if (outcome != SignInFailureOutcome.Counted)
            {
                throw new SignInLockedException(AuthMessages.SignInLocked);
            }

            throw;
        }

        await throttle.ResetAsync(reservation, CancellationToken.None);

        if (check == PasswordCheck.SuccessUpgradeNeeded)
        {
            await TryUpgradeAsync(user, request.Password, cancellationToken);
        }

        var token = accessTokenFactory.Create(user);
        return new LoggedInResponse(token.Token, token.ExpiresAt);
    }

    // Spec 0013, CB-3/CB-4 and Q3: the user typed the right password, so a failed background upgrade never fails
    // the sign-in; the old credential stays valid and the next sign-in tries again. Nothing about the credential is logged.
    private async Task TryUpgradeAsync(User user, string password, CancellationToken cancellationToken)
    {
        try
        {
            var replacement = hasher.Create(password);
            await userRepository.TryReplaceCredentialAsync(user.Id, user.PasswordHash, replacement, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogUpgradeFailed(user.Id, exception.GetType().Name);
        }
    }

    // Spec 0017, requirement 15: one warning line per lock, with the user id when the address belongs to a user — never the e-mail.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in locked for 15 minutes after repeated failed attempts; user {UserId}")]
    private partial void LogLocked(string userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password credential upgrade failed for user {UserId}: {ExceptionType}")]
    private partial void LogUpgradeFailed(Guid userId, string exceptionType);
}
