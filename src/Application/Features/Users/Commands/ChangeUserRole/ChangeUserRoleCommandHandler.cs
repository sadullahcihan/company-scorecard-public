using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Rules;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.ChangeUserRole;

/// <summary>
/// Under the organization's lock: staleness (409), not found (404), a deactivated user (400), the same role (200, nothing written, no event), the last
/// active Owner (400); then the new role, the access version raised by one (which ends the user's older tokens), one event and a save conditional on
/// the version the caller read.
/// </summary>
public sealed class ChangeUserRoleCommandHandler(
    UserAdminRules rules,
    IUserRepository userRepository,
    UserEventWriter eventWriter,
    UserListReader reader) : IRequestHandler<ChangeUserRoleCommand, UsersChangedResponse>
{
    public async Task<UsersChangedResponse> Handle(ChangeUserRoleCommand request, CancellationToken cancellationToken)
    {
        var version = request.Version!.Value;
        var newRole = Enum.Parse<Role>(request.Role!);
        var user = await rules.LoadTargetAsync(request.UserId, version, cancellationToken);

        rules.DeactivatedUserRoleShouldNotChange(user);
        if (user.Role == newRole)
        {
            return await reader.ReadChangedAsync(user.Id, cancellationToken);
        }

        if (user.Role == Role.Owner)
        {
            await rules.AnActiveOwnerShouldRemainAsync(cancellationToken);
        }

        var oldRole = user.Role;
        user.Role = newRole;
        user.AccessVersion = version + 1;
        await eventWriter.WriteRoleChangedAsync(user.Id, oldRole, newRole, cancellationToken);
        userRepository.ExpectVersion(user, version);
        await userRepository.SaveChangesAsync(cancellationToken);
        return await reader.ReadChangedAsync(user.Id, cancellationToken);
    }
}
