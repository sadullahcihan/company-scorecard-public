using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Auth.Queries.GetMe;

/// <summary>
/// The signed-in user and their organization, as the scorecard page shows them; allowed in a restricted session (spec 0017), so the app
/// learns from it that the password must be changed first. Nothing about the credential.
/// </summary>
public sealed record GetMeQuery : IRequest<MeResponse>, ISecuredRequest, IAllowedDuringPasswordChange
{
    public string[] Roles => RoleSets.Readers;
}

public sealed record MeResponse(string UserName, string Email, Role Role, MeOrganizationResponse Organization, bool PasswordChangeRequired);

public sealed record MeOrganizationResponse(string Name, string TimeZone, string Currency);

public sealed class GetMeQueryHandler(
    ICurrentUser currentUser,
    IUserRepository userRepository,
    IOrganizationRepository organizationRepository) : IRequestHandler<GetMeQuery, MeResponse>
{
    public async Task<MeResponse> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        // Both ids come from the token; the user lookup is tenant-filtered as well.
        var user = currentUser.UserId is { } userId
            ? await userRepository.GetByIdAsync(userId, cancellationToken)
            : null;
        var organization = currentUser.OrganizationId is { } organizationId
            ? await organizationRepository.GetByIdAsync(organizationId, cancellationToken)
            : null;

        if (user is null || organization is null || user.OrganizationId != organization.Id)
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        return new MeResponse(
            user.FullName,
            user.Email,
            user.Role,
            new MeOrganizationResponse(organization.Name, organization.TimeZone, organization.Currency),
            user.PasswordChangeRequired);
    }
}
