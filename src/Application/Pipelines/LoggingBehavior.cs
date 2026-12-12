using CompanyScorecard.Application.Services;
using Microsoft.Extensions.Logging;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Pipelines;

/// <summary>
/// Last pipeline step. Logs the request type, the user id and the outcome — never the request payload
/// (it can hold passwords; docs/security.md). Replaces the Core 2.0 LoggingBehavior, which serializes
/// the whole request.
/// </summary>
public sealed partial class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var started = timeProvider.GetTimestamp();
        try
        {
            var response = await next(cancellationToken);
            LogHandled(typeof(TRequest).Name, currentUser.UserId, timeProvider.GetElapsedTime(started).TotalMilliseconds);
            return response;
        }
        catch (Exception exception)
        {
            LogFailed(typeof(TRequest).Name, currentUser.UserId, exception.GetType().Name);
            throw;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{RequestName} handled for user {UserId} in {ElapsedMs} ms")]
    private partial void LogHandled(string requestName, Guid? userId, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{RequestName} failed for user {UserId}: {ExceptionType}")]
    private partial void LogFailed(string requestName, Guid? userId, string exceptionType);
}
