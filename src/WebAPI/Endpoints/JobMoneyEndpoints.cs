using CompanyScorecard.Application.Features.Jobs.Collections;
using CompanyScorecard.Application.Features.Jobs.Invoices;
using CompanyScorecard.Application.Features.Jobs.Terms;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>
/// The money writes of a job: invoice, collection, cancellations, payment term (spec 0009). Every body carries the job's
/// <c>version</c>; every answer is the refreshed job detail. Endpoints only send a mediator request (forbidden dependency 4).
/// </summary>
public static class JobMoneyEndpoints
{
    public static IEndpointRouteBuilder MapJobMoneyEndpoints(this IEndpointRouteBuilder app)
    {
        var jobs = app.MapGroup("/api/jobs");

        jobs.MapPost("/{id:guid}/plan-items/{itemId:guid}/invoice", async (Guid id, Guid itemId, RecordInvoiceRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var detail = await sender.Send(
                new RecordInvoiceCommand(id, itemId, body.Number, body.InvoiceDate, JsonNumber.ToDecimal(body.Amount), body.Version),
                cancellationToken);
            return TypedResults.Created($"/api/jobs/{id}", detail);
        });

        jobs.MapPost("/{id:guid}/invoices/{invoiceId:guid}/collections", async (Guid id, Guid invoiceId, RecordCollectionRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var detail = await sender.Send(
                new RecordCollectionCommand(id, invoiceId, body.Date, JsonNumber.ToDecimal(body.Amount), body.Note, body.Version),
                cancellationToken);
            return TypedResults.Created($"/api/jobs/{id}", detail);
        });

        jobs.MapPost("/{id:guid}/invoices/{invoiceId:guid}/cancel", async (Guid id, Guid invoiceId, CancelRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new CancelInvoiceCommand(id, invoiceId, body.Reason, body.Version), cancellationToken)));

        jobs.MapPost("/{id:guid}/collections/{collectionId:guid}/cancel", async (Guid id, Guid collectionId, CancelRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new CancelCollectionCommand(id, collectionId, body.Reason, body.Version), cancellationToken)));

        jobs.MapPut("/{id:guid}/payment-term", async (Guid id, ChangePaymentTermRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new ChangePaymentTermCommand(id, body.Days, body.Version), cancellationToken)));

        return app;
    }
}
