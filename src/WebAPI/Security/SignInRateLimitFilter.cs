using CompanyScorecard.WebAPI.ExceptionHandling;

namespace CompanyScorecard.WebAPI.Security;

/// <summary>
/// The per-address limit on <c>POST /api/auth/login</c> only (spec 0017, requirement 12): a refused request gets 429 with
/// <c>code: "RATE_LIMITED"</c> before the mediator runs, so no password is verified and no address key's count changes. The address is
/// the connection's remote address — rewritten from <c>X-Forwarded-For</c> only by a proxy listed in <c>Network:TrustedProxies</c>.
/// </summary>
public sealed class SignInRateLimitFilter(SignInAddressLimiter limiter) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var address = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!limiter.TryAcquire(address))
        {
            return new ProblemResult(ProblemResponses.RateLimited());
        }

        return await next(context);
    }

    private sealed class ProblemResult(Microsoft.AspNetCore.Mvc.ProblemDetails problem) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext) => ProblemResponses.WriteAsync(httpContext.Response, problem);
    }
}
