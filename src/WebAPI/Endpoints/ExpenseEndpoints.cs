using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Application.Features.Expenses.Commands.Create;
using CompanyScorecard.Application.Features.Expenses.Commands.Delete;
using CompanyScorecard.Application.Features.Expenses.Commands.MarkPaid;
using CompanyScorecard.Application.Features.Expenses.Commands.Update;
using CompanyScorecard.Application.Features.Expenses.Queries.GetById;
using CompanyScorecard.Application.Features.Expenses.Queries.GetJobs;
using CompanyScorecard.Application.Features.Expenses.Queries.GetList;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4). The organization comes from the token only.</summary>
public static class ExpenseEndpoints
{
    public static IEndpointRouteBuilder MapExpenseEndpoints(this IEndpointRouteBuilder app)
    {
        var expenses = app.MapGroup("/api/expenses");

        expenses.MapGet("/", async (ISender sender, CancellationToken cancellationToken, string? period, Guid? categoryId, string? payment, string? jobId, string? search, int pageIndex = 0) =>
            TypedResults.Ok(await sender.Send(new GetListExpenseQuery(period, categoryId, payment, jobId, search, pageIndex), cancellationToken)));

        // Before "/{id:guid}": the literal segment is the job picker, not an id.
        expenses.MapGet("/jobs", async (ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetJobsExpenseQuery(), cancellationToken)));

        expenses.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetByIdExpenseQuery(id), cancellationToken)));

        expenses.MapPost("/", async (ExpenseWriteRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var created = await sender.Send(
                new CreateExpenseCommand(ToInput(body.ExpenseDate, body.Amount, body.CategoryId, body.Supplier, body.Note, body.JobId, body.PaymentStatus, body.PaidOn, body.DueOn)),
                cancellationToken);
            return TypedResults.Created($"/api/expenses/{created.Id}", created);
        });

        expenses.MapPut("/{id:guid}", async (Guid id, UpdateExpenseRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(
                new UpdateExpenseCommand(
                    id,
                    ToInput(body.ExpenseDate, body.Amount, body.CategoryId, body.Supplier, body.Note, body.JobId, body.PaymentStatus, body.PaidOn, body.DueOn),
                    body.Version),
                cancellationToken)));

        expenses.MapPost("/{id:guid}/pay", async (Guid id, MarkPaidRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new MarkPaidExpenseCommand(id, body.PaidOn, body.Version), cancellationToken)));

        expenses.MapDelete("/{id:guid}", async (Guid id, uint? version, ISender sender, CancellationToken cancellationToken) =>
        {
            await sender.Send(new DeleteExpenseCommand(id, version), cancellationToken);
            return TypedResults.NoContent();
        });

        return app;
    }

    private static ExpenseInput ToInput(
        DateOnly? expenseDate,
        System.Text.Json.JsonElement amount,
        Guid? categoryId,
        string? supplier,
        string? note,
        Guid? jobId,
        string? paymentStatus,
        DateOnly? paidOn,
        DateOnly? dueOn) =>
        new(expenseDate, JsonNumber.ToDecimal(amount), categoryId, supplier, note, jobId, paymentStatus, paidOn, dueOn);
}
