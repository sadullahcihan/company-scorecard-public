using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Organizations.Queries.GetOrganizationSettings;

/// <summary>The caller's own organization profile (Owner only). The organization comes from the token, never from the request.</summary>
public sealed record GetOrganizationSettingsQuery : IRequest<OrganizationSettingsResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Owners;
}

public sealed class GetOrganizationSettingsQueryHandler(
    ICurrentUser currentUser,
    IOrganizationRepository organizationRepository) : IRequestHandler<GetOrganizationSettingsQuery, OrganizationSettingsResponse>
{
    public async Task<OrganizationSettingsResponse> Handle(GetOrganizationSettingsQuery request, CancellationToken cancellationToken)
    {
        var organization = currentUser.OrganizationId is { } organizationId
            ? await organizationRepository.GetByIdAsync(organizationId, cancellationToken)
            : null;

        return organization is null
            ? throw new AuthenticationFailedException(SecurityMessages.SessionEnded)
            : new OrganizationSettingsResponse(organization.Name, organization.FiscalYearStartMonth, organization.TimeZone, organization.Currency, organization.Version);
    }
}
