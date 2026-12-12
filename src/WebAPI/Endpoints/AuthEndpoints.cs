using CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;
using CompanyScorecard.Application.Features.Auth.Commands.Login;
using CompanyScorecard.Application.Features.Auth.Queries.GetMe;
using CompanyScorecard.WebAPI.Security;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.WebAPI.Endpoints;

public sealed record LoginRequest(string Email, string Password);

/// <summary>Endpoints only send a mediator request and map the result (forbidden dependency 4).</summary>
public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (LoginRequest body, ISender sender, CancellationToken cancellationToken) =>
                TypedResults.Ok(await sender.Send(new LoginCommand(body.Email, body.Password), cancellationToken)))
            .AllowAnonymous()
            .AddEndpointFilter<SignInRateLimitFilter>();

        app.MapGet("/api/me", async (ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new GetMeQuery(), cancellationToken)));

        // Spec 0017: the caller's own password only — no user or organization id is bound from the body, query or header.
        app.MapPut("/api/me/password", async (ChangePasswordRequest body, ISender sender, CancellationToken cancellationToken) =>
            TypedResults.Ok(await sender.Send(new ChangeOwnPasswordCommand(body.CurrentPassword, body.NewPassword, body.NewPasswordRepeat), cancellationToken)));

        return app;
    }
}

/// <summary>Only these three members are bound; <c>ToString</c> hides the passwords.</summary>
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? NewPasswordRepeat)
{
    public override string ToString() => nameof(ChangePasswordRequest);
}
