using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Users;

/// <summary>The Kullanıcılar list with the counts, built once here for the list query and for every write's answer (the server orders and counts, never the page).</summary>
public sealed class UserListReader(ICurrentUser currentUser, IUserRepository userRepository)
{
    public async Task<OrganizationUsersResponse> ReadAsync(CancellationToken cancellationToken)
    {
        var rows = await userRepository.GetOrganizationUsersAsync(cancellationToken);
        var items = rows
            .Select(u => new OrganizationUserResponse(u.Id, u.FullName, u.Email, u.Role, u.Status, u.AccessVersion, u.Id == currentUser.UserId))
            .ToList();
        return new OrganizationUsersResponse(
            items,
            items.Count,
            items.Count(u => u.Role == Role.Owner && u.Status == UserStatus.Active),
            items.Count(u => u.Status == UserStatus.Deactivated));
    }

    public async Task<UsersChangedResponse> ReadChangedAsync(Guid changedUserId, CancellationToken cancellationToken)
    {
        var list = await ReadAsync(cancellationToken);
        return new UsersChangedResponse(list.Items, list.Count, list.OwnerCount, list.DeactivatedCount, changedUserId);
    }
}
