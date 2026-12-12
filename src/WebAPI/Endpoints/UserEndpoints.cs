using CompanyScorecard.Application.Features.Users.Commands.AddUser;
using CompanyScorecard.Application.Features.Users.Commands.ChangeUserRole;
using CompanyScorecard.Application.Features.Users.Commands.DeactivateUser;
using CompanyScorecard.Application.Features.Users.Commands.ReactivateUser;
using CompanyScorecard.Application.Features.Users.Commands.ResetUserPassword;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>
/// User administration (spec 0012, API v0.7). Endpoints only send a mediator request and map the result (forbidden dependency 4). The organization
/// comes from the token only: an id in the body, query or header is never read. Every write answers with the whole list and the changed user's id.
/// </summary>
public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/api/organization/users");

        users.MapPost("/", async (AddUserRequest body, ISender sender, CancellationToken cancellationToken) =>
        {
            var created = await sender.Send(new AddUserCommand(body.FullName, body.Email, body.Role, body.Password), cancellationToken);
            return TypedResults.Created($"/api/organization/users/{created.ChangedUserId}", created);
        });

        users.MapPut("/{id:guid}/role", async (Guid id, ChangeUserRoleRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new ChangeUserRoleCommand(id, body.Role, body.Version), cancellationToken)));

        users.MapPost("/{id:guid}/deactivate", async (Guid id, UserVersionRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new DeactivateUserCommand(id, body.Version), cancellationToken)));

        users.MapPost("/{id:guid}/reactivate", async (Guid id, UserVersionRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new ReactivateUserCommand(id, body.Version), cancellationToken)));

        users.MapPost("/{id:guid}/password-reset", async (Guid id, ResetUserPasswordRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new ResetUserPasswordCommand(id, body.Version, body.TemporaryPassword), cancellationToken)));

        return app;
    }
}

/// <summary>Only these four members are bound; <c>organizationId</c> or anything else in the body is never read. <c>ToString</c> hides the password and e-mail.</summary>
public sealed record AddUserRequest(string? FullName, string? Email, string? Role, string? Password)
{
    public override string ToString() => nameof(AddUserRequest);
}

public sealed record ChangeUserRoleRequest(string? Role, int? Version);

/// <summary>Only these two members are bound. <c>ToString</c> hides the password.</summary>
public sealed record ResetUserPasswordRequest(int? Version, string? TemporaryPassword)
{
    public override string ToString() => nameof(ResetUserPasswordRequest);
}

public sealed record UserVersionRequest(int? Version);
