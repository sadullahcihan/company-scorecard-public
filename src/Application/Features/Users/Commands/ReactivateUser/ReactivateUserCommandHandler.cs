using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Rules;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.ReactivateUser;

/// <summary>Under the organization's lock: staleness (409), not found (404), already active (200, nothing written, no event); then the status, the version raised by one, one event.</summary>
public sealed class ReactivateUserCommandHandler(
    UserAdminRules rules,
    IUserRepository userRepository,
    UserEventWriter eventWriter,
    UserListReader reader) : IRequestHandler<ReactivateUserCommand, UsersChangedResponse>
{
    public async Task<UsersChangedResponse> Handle(ReactivateUserCommand request, CancellationToken cancellationToken)
    {
        var version = request.Version!.Value;
        var user = await rules.LoadTargetAsync(request.UserId, version, cancellationToken);

        if (user.Status == UserStatus.Active)
        {
            return await reader.ReadChangedAsync(user.Id, cancellationToken);
        }

        user.Status = UserStatus.Active;
        user.AccessVersion = version + 1;
        await eventWriter.WriteStatusChangedAsync(user.Id, UserEventType.Reactivated, cancellationToken);
        userRepository.ExpectVersion(user, version);
        await userRepository.SaveChangesAsync(cancellationToken);
        return await reader.ReadChangedAsync(user.Id, cancellationToken);
    }
}
