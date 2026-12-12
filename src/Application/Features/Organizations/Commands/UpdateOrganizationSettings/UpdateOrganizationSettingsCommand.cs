using CompanyScorecard.Application.Common.Security;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Organizations.Commands.UpdateOrganizationSettings;

/// <summary>
/// Saves the organization's name and fiscal-year start (Owner only). <c>Version</c> is the xmin the caller read; time zone and
/// currency are not part of the request and cannot be changed. The organization comes from the token only.
/// </summary>
public sealed record UpdateOrganizationSettingsCommand(string? Name, int? FiscalYearStartMonth, uint? Version)
    : IRequest<OrganizationSettingsResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.Owners;
}
