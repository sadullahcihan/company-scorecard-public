using CompanyScorecard.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NArchitecture.Core.CrossCuttingConcerns.Exception.WebApi.HttpProblemDetails;
using NArchitecture.Core.CrossCuttingConcerns.Exception.WebApi.Middleware;
using CoreLogger = NArchitecture.Core.CrossCuttingConcerns.Logging.Abstraction.ILogger;
using CoreValidationProblemDetails = NArchitecture.Core.CrossCuttingConcerns.Exception.WebApi.HttpProblemDetails.ValidationProblemDetails;

namespace CompanyScorecard.WebAPI.ExceptionHandling;

/// <summary>
/// The Core 2.0 exception middleware with the project's mapping (docs/conventions.md, Error handling):
/// RFC 7807 ProblemDetails as application/problem+json in camelCase; AuthorizationException → 403
/// (Core maps it to 401); failed authentication → 401; NotFound → 404; Validation/Business → 400;
/// a concurrent quote change (ConcurrencyConflictException) → 409; a locked address key (SignInLockedException) → 429 with
/// <c>code: "SIGN_IN_LOCKED"</c> (spec 0017, plan R2);
/// anything else → 500 with a plain message. Details go to the log only, never to the user; expected
/// exceptions (incl. BadHttpRequestException, whose message holds the raw bound value) are logged by
/// type name only.
/// </summary>
public sealed partial class ScorecardExceptionMiddleware(
    RequestDelegate next,
    IHttpContextAccessor contextAccessor,
    CoreLogger coreLogger,
    ILogger<ScorecardExceptionMiddleware> logger) : ExceptionMiddleware(next, contextAccessor, coreLogger)
{
    public const string UnexpectedErrorMessage = "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin.";
    public const string BadRequestMessage = "İstek okunamadı.";

    protected override Task HandleExceptionAsync(HttpResponse response, dynamic exception) =>
        WriteProblemAsync(response, (Exception)exception);

    protected override Task LogException(HttpContext context, Exception exception)
    {
        if (exception is AuthenticationFailedException or AuthorizationException or NotFoundException
            or ValidationException or BusinessException or BadHttpRequestException
            or ConcurrencyConflictException or SignInLockedException or PasswordChangeRequiredException)
        {
            LogExpected(context.Request.Method, context.Request.Path, exception.GetType().Name);
        }
        else
        {
            LogUnexpected(exception, context.Request.Method, context.Request.Path);
        }

        return Task.CompletedTask;
    }

    private static Task WriteProblemAsync(HttpResponse response, Exception exception)
    {
        if (response.HasStarted)
        {
            return Task.CompletedTask;
        }

        ProblemDetails problem = exception switch
        {
            AuthenticationFailedException => new ProblemDetails
            {
                Title = "Authentication failed",
                Detail = exception.Message,
                Status = StatusCodes.Status401Unauthorized,
                Type = "https://example.com/probs/authentication",
            },
            ConcurrencyConflictException => new ProblemDetails
            {
                Title = "Conflict",
                Detail = exception.Message,
                Status = StatusCodes.Status409Conflict,
                Type = "https://example.com/probs/conflict",
            },
            SignInLockedException => ProblemResponses.SignInLocked(exception.Message),
            PasswordChangeRequiredException => ProblemResponses.PasswordChangeRequired(exception.Message),
            AuthorizationException => new AuthorizationProblemDetails(exception.Message) { Status = StatusCodes.Status403Forbidden },
            NotFoundException => new NotFoundProblemDetails(exception.Message),
            ValidationException validation => new CoreValidationProblemDetails(validation.Errors),
            BusinessException => new BusinessProblemDetails(exception.Message),
            BadHttpRequestException => new BusinessProblemDetails(BadRequestMessage),
            _ => new InternalServerErrorProblemDetails(UnexpectedErrorMessage) { Detail = UnexpectedErrorMessage },
        };

        response.Clear();
        return ProblemResponses.WriteAsync(response, problem);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Method} {Path} refused: {ExceptionType}")]
    private partial void LogExpected(string method, string path, string exceptionType);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Method} {Path} failed")]
    private partial void LogUnexpected(Exception exception, string method, string path);
}
