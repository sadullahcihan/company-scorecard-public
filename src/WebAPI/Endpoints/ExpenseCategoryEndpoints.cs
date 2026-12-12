using CompanyScorecard.Application.Features.ExpenseCategories.Commands.Create;
using CompanyScorecard.Application.Features.ExpenseCategories.Commands.Delete;
using CompanyScorecard.Application.Features.ExpenseCategories.Commands.Rename;
using CompanyScorecard.Application.Features.ExpenseCategories.Queries.GetList;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4). The organization comes from the token only.</summary>
public static class ExpenseCategoryEndpoints
{
    public static IEndpointRouteBuilder MapExpenseCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var categories = app.MapGroup("/api/expense-categories");

        categories.MapGet("/", async (ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetListExpenseCategoryQuery(), cancellationToken)));

        categories.MapPost("/", async (CategoryCreateRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var created = await sender.Send(new CreateExpenseCategoryCommand(body.Name), cancellationToken);
            return TypedResults.Created($"/api/expense-categories/{created.Id}", created);
        });

        categories.MapPut("/{id:guid}", async (Guid id, CategoryRenameRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new RenameExpenseCategoryCommand(id, body.Name, body.Version), cancellationToken)));

        categories.MapDelete("/{id:guid}", async (Guid id, uint? version, ISender sender, CancellationToken cancellationToken) =>
        {
            await sender.Send(new DeleteExpenseCategoryCommand(id, version), cancellationToken);
            return TypedResults.NoContent();
        });

        return app;
    }
}
