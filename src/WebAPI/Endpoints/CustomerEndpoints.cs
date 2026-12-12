using CompanyScorecard.Application.Features.Customers.Commands.Create;
using CompanyScorecard.Application.Features.Customers.Commands.Delete;
using CompanyScorecard.Application.Features.Customers.Commands.Update;
using CompanyScorecard.Application.Features.Customers.Queries.GetById;
using CompanyScorecard.Application.Features.Customers.Queries.GetList;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>Customer write body. Deliberately has no organization id: the tenant comes from the token only.</summary>
public sealed record CustomerWriteRequest(string Title, string? Contact, string[]? Tags = null);

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4).</summary>
public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var customers = app.MapGroup("/api/customers");

        customers.MapGet("/", async (ISender sender, CancellationToken cancellationToken, int pageIndex = 0, int pageSize = 20) =>
            TypedResults.Ok(await sender.Send(new GetListCustomerQuery(pageIndex, pageSize), cancellationToken)));

        customers.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetByIdCustomerQuery(id), cancellationToken)));

        customers.MapPost("/", async (CustomerWriteRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var created = await sender.Send(new CreateCustomerCommand(body.Title, body.Contact, body.Tags), cancellationToken);
            return TypedResults.Created($"/api/customers/{created.Id}", created);
        });

        customers.MapPut("/{id:guid}", async (Guid id, CustomerWriteRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new UpdateCustomerCommand(id, body.Title, body.Contact, body.Tags), cancellationToken)));

        customers.MapDelete("/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            await sender.Send(new DeleteCustomerCommand(id), cancellationToken);
            return TypedResults.NoContent();
        });

        return app;
    }
}
