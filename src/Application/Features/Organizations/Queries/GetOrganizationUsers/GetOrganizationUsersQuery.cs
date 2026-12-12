using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Users;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Organizations.Queries.GetOrganizationUsers;

/// <summary>Every user of the caller's organization, active and deactivated, with role, status and e-mail (Owner only); the tenant filter restricts the read, counts come from here, not the page.</summary>
public sealed record GetOrganizationUsersQuery : IRequest<OrganizationUsersResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Owners;
}

public sealed class GetOrganizationUsersQueryHandler(UserListReader reader) : IRequestHandler<GetOrganizationUsersQuery, OrganizationUsersResponse>
{
    public Task<OrganizationUsersResponse> Handle(GetOrganizationUsersQuery request, CancellationToken cancellationToken) =>
        reader.ReadAsync(cancellationToken);
}
