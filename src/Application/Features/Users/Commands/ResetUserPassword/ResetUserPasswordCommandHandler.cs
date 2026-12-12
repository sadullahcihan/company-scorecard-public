using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Rules;
using CompanyScorecard.Application.Services.AfterCommit;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Application.Services.SignIn;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.ResetUserPassword;

/// <summary>
/// Under the organization's lock: staleness (409), not found (404), own or deactivated target (400); then the new credential, the forced-change
/// flag, the access version raised by one (every session of the user ends), one event and a save conditional on the version the caller read.
/// The sign-in lock of the user's address is cleared only after the commit (plan R1).
/// </summary>
public sealed class ResetUserPasswordCommandHandler(
    UserAdminRules rules,
    IUserRepository userRepository,
    IPasswordCredentialHasher hasher,
    UserEventWriter eventWriter,
    UserListReader reader,
    ISignInThrottle throttle,
    IAfterCommitActions afterCommit) : IRequestHandler<ResetUserPasswordCommand, UsersChangedResponse>
{
    public async Task<UsersChangedResponse> Handle(ResetUserPasswordCommand request, CancellationToken cancellationToken)
    {
        var version = request.Version!.Value;
        var user = await rules.LoadTargetAsync(request.UserId, version, cancellationToken);
        rules.PasswordShouldBeResettable(user);

        var credential = hasher.Create(request.TemporaryPassword!);
        user.PasswordHash = credential.Hash;
        user.PasswordSalt = credential.Salt;
        user.PasswordChangeRequired = true;
        user.AccessVersion = version + 1;
        await eventWriter.WritePasswordResetAsync(user.Id, cancellationToken);
        userRepository.ExpectVersion(user, version);
        await userRepository.SaveChangesAsync(cancellationToken);

        var email = user.Email;
        afterCommit.Enqueue(ct => throttle.ClearAsync(email, ct));
        return await reader.ReadChangedAsync(user.Id, cancellationToken);
    }
}
