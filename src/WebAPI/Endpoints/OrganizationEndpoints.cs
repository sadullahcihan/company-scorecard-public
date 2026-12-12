using System.Text.Json;
using CompanyScorecard.Application.Features.Organizations.Commands.UpdateOrganizationSettings;
using CompanyScorecard.Application.Features.Organizations.Queries.GetOrganizationSettings;
using CompanyScorecard.Application.Features.Organizations.Queries.GetOrganizationUsers;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4). The organization comes from the token only: an id in the body, query or header is never read.</summary>
public static class OrganizationEndpoints
{
    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        var organization = app.MapGroup("/api/organization");

        organization.MapGet("/settings", async (ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetOrganizationSettingsQuery(), cancellationToken)));

        organization.MapPut("/settings", async (UpdateOrganizationSettingsRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(
                new UpdateOrganizationSettingsCommand(body.Name, JsonNumber.ToInt32(body.FiscalYearStartMonth), body.Version),
                cancellationToken)));

        organization.MapGet("/users", async (ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetOrganizationUsersQuery(), cancellationToken)));

        return app;
    }
}

/// <summary>
/// The month is a raw JSON value so a missing, text or fractional month reaches the validator and answers on the field (see <see cref="JsonNumber"/>);
/// any other member of the body (<c>timeZone</c>, <c>currency</c>, <c>organizationId</c>) is not bound and so never read.
/// </summary>
public sealed record UpdateOrganizationSettingsRequest(string? Name, JsonElement FiscalYearStartMonth, uint? Version);
