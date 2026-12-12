using CompanyScorecard.Application.Features.Jobs.Commands.SavePlan;
using CompanyScorecard.Application.Features.Jobs.Queries.GetById;
using CompanyScorecard.Application.Features.Jobs.Queries.GetByNumber;
using CompanyScorecard.Application.Features.Jobs.Queries.GetList;
using CompanyScorecard.Application.Features.Jobs.Queries.GetNextNumber;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4).</summary>
public static class JobEndpoints
{
    public static IEndpointRouteBuilder MapJobEndpoints(this IEndpointRouteBuilder app)
    {
        var jobs = app.MapGroup("/api/jobs");

        jobs.MapGet("/", async (ISender sender, CancellationToken cancellationToken, string? status, Guid? responsibleId, string? collection, string? search, int pageIndex = 0) =>
            TypedResults.Ok(await sender.Send(new GetListJobQuery(status, responsibleId, collection, search, pageIndex), cancellationToken)));

        jobs.MapGet("/next-number", async (ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetNextNumberJobQuery(), cancellationToken)));

        jobs.MapGet("/by-number/{number}", async (string number, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetByNumberJobQuery(number), cancellationToken)));

        jobs.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetByIdJobQuery(id), cancellationToken)));

        jobs.MapPut("/{id:guid}/plan", async (Guid id, SavePlanRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(
                new SavePlanCommand(
                    id,
                    body.Items?.Select(item => item is null ? new PlanItemInput(null, null, null, null, null) : new PlanItemInput(item.Id, item.Name, item.Type, item.ExpectedDate, JsonNumber.ToDecimal(item.Amount))).ToList(),
                    body.Version),
                cancellationToken)));

        app.MapJobMoneyEndpoints();

        return app;
    }
}
