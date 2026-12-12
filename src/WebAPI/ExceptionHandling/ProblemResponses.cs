using System.Text.Json;
using CompanyScorecard.Application.Common.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace CompanyScorecard.WebAPI.ExceptionHandling;

/// <summary>The one way the API writes a ProblemDetails body: application/problem+json in camelCase.</summary>
public static class ProblemResponses
{
    public const string UnsupportedMediaTypeMessage = "İstek biçimi desteklenmiyor.";
    public const string MethodNotAllowedMessage = "Bu işlem bu adreste desteklenmiyor.";
    public const string RouteNotFoundMessage = "İstenen adres bulunamadı.";
    public const string RequestNotProcessedMessage = "İstek işlenemedi.";

    /// <summary>Spec 0017, requirement 12 (amber on the sign-in page).</summary>
    public const string RateLimitedMessage = "Çok fazla giriş denemesi. Bir dakika sonra yeniden dene.";

    /// <summary>The stable <c>code</c> member the SPA reads to tell the two 429s apart (spec 0017, plan R2).</summary>
    public const string SignInLockedCode = "SIGN_IN_LOCKED";

    public const string RateLimitedCode = "RATE_LIMITED";

    public const string PasswordChangeRequiredCode = "PASSWORD_CHANGE_REQUIRED";

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>429 for a locked address key: no address, count or time left; byte-identical for every address.</summary>
    public static ProblemDetails SignInLocked(string detail) =>
        WithCode(
            new ProblemDetails
            {
                Title = "Too many failed attempts",
                Detail = detail,
                Status = StatusCodes.Status429TooManyRequests,
                Type = "https://example.com/probs/sign-in-locked",
            },
            SignInLockedCode);

    /// <summary>429 for too many sign-in requests from one client address: nothing about the limit or time left.</summary>
    public static ProblemDetails RateLimited() =>
        WithCode(
            new ProblemDetails
            {
                Title = "Too many requests",
                Detail = RateLimitedMessage,
                Status = StatusCodes.Status429TooManyRequests,
                Type = "https://example.com/probs/rate-limited",
            },
            RateLimitedCode);

    /// <summary>403 for a restricted session outside its allow-list (spec 0017, requirement 6): no data.</summary>
    public static ProblemDetails PasswordChangeRequired(string detail) =>
        WithCode(
            new ProblemDetails
            {
                Title = "Password change required",
                Detail = detail,
                Status = StatusCodes.Status403Forbidden,
                Type = "https://example.com/probs/password-change-required",
            },
            PasswordChangeRequiredCode);

    private static ProblemDetails WithCode(ProblemDetails problem, string code)
    {
        problem.Extensions["code"] = code;
        return problem;
    }

    /// <summary>401 for a missing, tampered or expired token — the SPA shows "session ended".</summary>
    public static Task WriteSessionEndedAsync(HttpResponse response) =>
        WriteAsync(response, new ProblemDetails
        {
            Title = "Authentication failed",
            Detail = SecurityMessages.SessionEnded,
            Status = StatusCodes.Status401Unauthorized,
            Type = "https://example.com/probs/authentication",
        });

    /// <summary>
    /// A bodiless error status set by the framework without an exception (415 wrong Content-Type,
    /// 405 wrong method, 404 unknown route): the same plain shape as the exception middleware's.
    /// </summary>
    public static Task WriteStatusCodeAsync(HttpResponse response) =>
        WriteAsync(response, new ProblemDetails
        {
            Title = ReasonPhrases.GetReasonPhrase(response.StatusCode),
            Detail = response.StatusCode switch
            {
                StatusCodes.Status415UnsupportedMediaType => UnsupportedMediaTypeMessage,
                StatusCodes.Status405MethodNotAllowed => MethodNotAllowedMessage,
                StatusCodes.Status404NotFound => RouteNotFoundMessage,
                _ => RequestNotProcessedMessage,
            },
            Status = response.StatusCode,
            Type = "https://example.com/probs/request",
        });

    public static Task WriteAsync(HttpResponse response, ProblemDetails problem)
    {
        response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        response.ContentType = "application/problem+json";
        return response.WriteAsync(JsonSerializer.Serialize(problem, problem.GetType(), _jsonOptions));
    }
}
