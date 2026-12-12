using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Organizations.Constants;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Organizations.Commands.UpdateOrganizationSettings;

/// <summary>
/// Loads the caller's own organization (from the token), refuses a stale version at once (409, also when nothing changed), then
/// applies the changed fields, writes one event per changed field and saves with the xmin condition, so two saves from one version
/// cannot both win. A save that changes nothing writes nothing: no event, no save, the same version. There is no business rule after
/// the version check (the validator holds every field rule), so no T-16 re-read is needed here.
/// </summary>
public sealed class UpdateOrganizationSettingsCommandHandler(
    ICurrentUser currentUser,
    IOrganizationRepository organizationRepository,
    OrganizationEventWriter eventWriter) : IRequestHandler<UpdateOrganizationSettingsCommand, OrganizationSettingsResponse>
{
    public async Task<OrganizationSettingsResponse> Handle(UpdateOrganizationSettingsCommand request, CancellationToken cancellationToken)
    {
        var organization = currentUser.OrganizationId is { } organizationId
            ? await organizationRepository.GetForUpdateAsync(organizationId, cancellationToken)
            : null;
        if (organization is null)
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        var version = request.Version!.Value;
        if (organization.Version != version)
        {
            throw new ConcurrencyConflictException(OrganizationsMessages.ConcurrencyConflict);
        }

        var name = request.Name!.Trim();
        var month = request.FiscalYearStartMonth!.Value;
        var changes = OrganizationProfileChanges.Detect(organization.Name, organization.FiscalYearStartMonth, name, month);
        if (changes.Count == 0)
        {
            return ToResponse(organization);
        }

        organization.Name = name;
        organization.FiscalYearStartMonth = month;
        foreach (var change in changes)
        {
            await eventWriter.WriteAsync(organization.Id, change, cancellationToken);
        }

        organizationRepository.ExpectVersion(organization, version);
        await organizationRepository.SaveChangesAsync(cancellationToken);
        return ToResponse(organization);
    }

    private static OrganizationSettingsResponse ToResponse(Domain.Entities.Organization organization) =>
        new(organization.Name, organization.FiscalYearStartMonth, organization.TimeZone, organization.Currency, organization.Version);
}
