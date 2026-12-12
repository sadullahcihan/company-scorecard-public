using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Auth.Commands.Login;
using CompanyScorecard.Application.Features.Auth.Constants;
using CompanyScorecard.Application.Features.Auth.Rules;
using CompanyScorecard.Application.Features.Users;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Services.SignIn;
using CompanyScorecard.Domain.Enums;
using Microsoft.Extensions.Logging;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;

/// <summary>
/// Verifies the current password under the address key's lock (a wrong one counts as a failed attempt, requirement 4), then in one save
/// (one database transaction):
/// the new credential at the current hashing, the forced-change flag cleared, <c>AccessVersion + 1</c> (every other session of the user ends,
/// requirement 5; T-20) and one event (requirement 15). The save is conditional on the version the session holds, so of two parallel
/// changes one wins and the other gets 409 (requirement 11). Answers a fresh 15-minute token for this session (plan R3).
/// </summary>
public sealed partial class ChangeOwnPasswordCommandHandler(
    ICurrentUser currentUser,
    IUserRepository userRepository,
    AuthBusinessRules authBusinessRules,
    IPasswordCredentialHasher hasher,
    ISignInThrottle throttle,
    UserEventWriter eventWriter,
    IAccessTokenFactory accessTokenFactory,
    ILogger<ChangeOwnPasswordCommandHandler> logger) : IRequestHandler<ChangeOwnPasswordCommand, LoggedInResponse>
{
    public async Task<LoggedInResponse> Handle(ChangeOwnPasswordCommand request, CancellationToken cancellationToken)
    {
        // The user comes from the session only; the tenant filter applies as well (requirement 16).
        var user = currentUser.UserId is { } userId
            ? await userRepository.GetForUpdateAsync(userId, cancellationToken)
            : null;
        if (user is null || user.AccessVersion != currentUser.AccessVersion)
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        var forced = user.PasswordChangeRequired;
        if (request.CurrentPassword!.Length > AuthMessages.SubmittedPasswordMaxLength)
        {
            // Review R-3: no password this long can be right (sign-in refuses it), so it is answered as a wrong one without hashing it
            // — and, like sign-in's refused over-long input, without counting it toward the lock.
            throw WrongCurrentPassword(forced);
        }

        var reservation = await throttle.ReserveAsync(user.Email, cancellationToken)
            ?? throw new SignInLockedException(AuthMessages.ChangeLocked);

        if (authBusinessRules.VerifyOrDummy(user, request.CurrentPassword!) == PasswordCheck.Failed)
        {
            var outcome = await throttle.RecordFailureAsync(reservation, CancellationToken.None);
            if (outcome == SignInFailureOutcome.LockedNow)
            {
                LogLocked(user.Id);
            }

            if (outcome != SignInFailureOutcome.Counted)
            {
                throw new SignInLockedException(AuthMessages.ChangeLocked);
            }

            throw WrongCurrentPassword(forced);
        }

        var credential = hasher.Create(request.NewPassword!);
        userRepository.ExpectVersion(user, user.AccessVersion);
        user.PasswordHash = credential.Hash;
        user.PasswordSalt = credential.Salt;
        user.PasswordChangeRequired = false;
        user.AccessVersion++;
        try
        {
            await eventWriter.WritePasswordChangedAsync(user.Id, forced ? UserEventType.InitialPasswordSet : UserEventType.PasswordChanged, cancellationToken);
            await userRepository.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Review R-2: the current password was right, so a failed save (a parallel change's 409, a database error) is not a failed
            // attempt — the reservation is withdrawn before the error goes on.
            await throttle.ReleaseAsync(reservation, CancellationToken.None);
            throw;
        }

        await throttle.ResetAsync(reservation, CancellationToken.None);
        var token = accessTokenFactory.Create(user);
        return new LoggedInResponse(token.Token, token.ExpiresAt);
    }

    private static ValidationException WrongCurrentPassword(bool forced) => new(
    [
        new ValidationExceptionModel
        {
            Property = nameof(ChangeOwnPasswordCommand.CurrentPassword),
            Errors = [forced ? AuthMessages.InitialPasswordWrong : AuthMessages.CurrentPasswordWrong],
        },
    ]);

    // Spec 0017, requirement 15: one warning line per lock, with the user id — never the e-mail.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in locked for 15 minutes after repeated failed attempts; user {UserId}")]
    private partial void LogLocked(Guid userId);
}
