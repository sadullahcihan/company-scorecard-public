using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Rules;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.DeactivateUser;

/// <summary>Under the organization's lock: staleness (409), not found (404), already deactivated (200, nothing written, no event), the last active Owner (400); then the status, the version raised by one, one event.</summary>
public sealed class DeactivateUserCommandHandler(
    UserAdminRules rules,
    IUserRepository userRepository,
    UserEventWriter eventWriter,
    UserListReader reader) : IRequestHandler<DeactivateUserCommand, UsersChangedResponse>
{
    public async Task<UsersChangedResponse> Handle(DeactivateUserCommand request, CancellationToken cancellationToken)
    {
        var version = request.Version!.Value;
        var user = await rules.LoadTargetAsync(request.UserId, version, cancellationToken);

        if (user.Status == UserStatus.Deactivated)
        {
            return await reader.ReadChangedAsync(user.Id, cancellationToken);
        }

        if (user.Role == Role.Owner)
        {
            await rules.AnActiveOwnerShouldRemainAsync(cancellationToken);
        }

        user.Status = UserStatus.Deactivated;
        user.AccessVersion = version + 1;
        await eventWriter.WriteStatusChangedAsync(user.Id, UserEventType.Deactivated, cancellationToken);
        userRepository.ExpectVersion(user, version);
        await userRepository.SaveChangesAsync(cancellationToken);
        return await reader.ReadChangedAsync(user.Id, cancellationToken);
    }
}
