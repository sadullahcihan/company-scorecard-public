using System.Text.Json;
using CompanyScorecard.Application.Features.Quotes.Commands.AddRevision;
using CompanyScorecard.Application.Features.Quotes.Commands.Close;
using CompanyScorecard.Application.Features.Quotes.Commands.Create;
using CompanyScorecard.Application.Features.Quotes.Commands.Send;
using CompanyScorecard.Application.Features.Quotes.Commands.UpdateDraft;
using CompanyScorecard.Application.Features.Quotes.Queries.GetById;
using CompanyScorecard.Application.Features.Quotes.Queries.GetByNumber;
using CompanyScorecard.Application.Features.Quotes.Queries.GetList;
using CompanyScorecard.Application.Features.Quotes.Queries.GetResponsibles;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>
/// Quote write bodies. Deliberately no organization or responsible id: both come from the token.
/// <c>Amount</c> is a raw JSON value so "not a number" reaches the validator (see <see cref="JsonNumber"/>).
/// </summary>
public sealed record QuoteWriteRequest(Guid? CustomerId, string? Title, JsonElement Amount, DateOnly? ValidUntil, string? ScopeNote, uint? Version);

public sealed record QuoteRevisionRequest(JsonElement Amount, DateOnly? ValidUntil, string? ScopeNote, string? ChangeNote, uint? Version);

public sealed record QuoteVersionRequest(uint? Version);

public sealed record QuoteCloseRequest(string? Outcome, string? LostReason, string? LostNote, uint? Version);

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4).</summary>
public static class QuoteEndpoints
{
    public static IEndpointRouteBuilder MapQuoteEndpoints(this IEndpointRouteBuilder app)
    {
        var quotes = app.MapGroup("/api/quotes");

        quotes.MapGet("/", async (ISender sender, CancellationToken cancellationToken, string? status, Guid? responsibleId, string? search, int pageIndex = 0) =>
            TypedResults.Ok(await sender.Send(new GetListQuoteQuery(status, responsibleId, search, pageIndex), cancellationToken)));

        quotes.MapGet("/responsibles", async (ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetResponsiblesQuoteQuery(), cancellationToken)));

        quotes.MapGet("/by-number/{number}", async (string number, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetByNumberQuoteQuery(number), cancellationToken)));

        quotes.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetByIdQuoteQuery(id), cancellationToken)));

        quotes.MapPost("/", async (QuoteWriteRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var created = await sender.Send(
                new CreateQuoteCommand(body.CustomerId, body.Title, JsonNumber.ToDecimal(body.Amount), body.ValidUntil, body.ScopeNote),
                cancellationToken);
            return TypedResults.Created($"/api/quotes/{created.Id}", created);
        });

        quotes.MapPut("/{id:guid}", async (Guid id, QuoteWriteRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(
                new UpdateDraftQuoteCommand(id, body.CustomerId, body.Title, JsonNumber.ToDecimal(body.Amount), body.ValidUntil, body.ScopeNote, body.Version),
                cancellationToken)));

        quotes.MapPost("/{id:guid}/send", async (Guid id, QuoteVersionRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new SendQuoteCommand(id, body.Version), cancellationToken)));

        quotes.MapPost("/{id:guid}/revisions", async (Guid id, QuoteRevisionRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var revised = await sender.Send(
                new AddQuoteRevisionCommand(id, JsonNumber.ToDecimal(body.Amount), body.ValidUntil, body.ScopeNote, body.ChangeNote, body.Version),
                cancellationToken);
            return TypedResults.Created($"/api/quotes/{revised.Id}", revised);
        });

        quotes.MapPost("/{id:guid}/close", async (Guid id, QuoteCloseRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new CloseQuoteCommand(id, body.Outcome, body.LostReason, body.LostNote, body.Version), cancellationToken)));

        return app;
    }
}
