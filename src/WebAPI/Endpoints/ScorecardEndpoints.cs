using CompanyScorecard.Application.Features.Scorecard.Queries.GetKarne;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4). The organization comes from the token only.</summary>
public static class ScorecardEndpoints
{
    public static IEndpointRouteBuilder MapScorecardEndpoints(this IEndpointRouteBuilder app)
    {
        var scorecard = app.MapGroup("/api/scorecard");

        scorecard.MapGet("/karne", async (ISender sender, CancellationToken cancellationToken, string? period) =>
            TypedResults.Ok(await sender.Send(new GetKarneScorecardQuery(period), cancellationToken)));

        return app;
    }
}
