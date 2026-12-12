using CompanyScorecard.Application.Features.Targets.Commands.SaveTargetYear;
using CompanyScorecard.Application.Features.Targets.Queries.GetTargetYear;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4). The organization comes from the token only: an id in the body, query or header is never read.</summary>
public static class TargetEndpoints
{
    public static IEndpointRouteBuilder MapTargetEndpoints(this IEndpointRouteBuilder app)
    {
        var targets = app.MapGroup("/api/targets");

        targets.MapGet("/", async (string? year, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetTargetYearQuery(year), cancellationToken)));

        targets.MapPut("/{year:int}", async (int year, SaveTargetYearRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(
                new SaveTargetYearCommand(year, body.Version, (body.Months ?? []).Select(m => new TargetMonthInput(m.Month, m.Amount)).ToList()),
                cancellationToken)));

        return app;
    }
}

/// <summary>The twelve months of the year; any other member of the body (<c>organizationId</c>) is not bound and so never read.</summary>
public sealed record SaveTargetYearRequest(uint? Version, IReadOnlyList<SaveTargetMonthRequest>? Months);

public sealed record SaveTargetMonthRequest(int Month, decimal? Amount);
