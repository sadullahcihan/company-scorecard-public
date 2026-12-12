using CoreLogger = NArchitecture.Core.CrossCuttingConcerns.Logging.Abstraction.ILogger;

namespace CompanyScorecard.WebAPI.ExceptionHandling;

/// <summary>Satisfies the Core 2.0 ExceptionMiddleware constructor with Microsoft.Extensions.Logging (no Serilog package).</summary>
public sealed partial class CoreLoggerAdapter(ILogger<CoreLoggerAdapter> logger) : CoreLogger
{
    public void Trace(string message) => Log(LogLevel.Trace, message);

    public void Critical(string message) => Log(LogLevel.Critical, message);

    public void Information(string message) => Log(LogLevel.Information, message);

    public void Warning(string message) => Log(LogLevel.Warning, message);

    public void Debug(string message) => Log(LogLevel.Debug, message);

    public void Error(string message) => Log(LogLevel.Error, message);

    [LoggerMessage(Message = "{Message}")]
    private partial void Log(LogLevel level, string message);
}
