using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CompanyScorecard.Persistence.Seeding;

/// <summary>
/// Spec 0017, requirement 14 (plan R7): at start-up, in every environment, one log line with the number of users whose stored credential
/// is not in the current format — a count only, never an id, an e-mail or a credential — so a non-zero count anywhere is visible.
/// </summary>
public static partial class CredentialCensus
{
    /// <summary>How many of the credentials are not in the current format (the removed legacy shape, malformed, or anything else).</summary>
    public static int CountNonCurrent(IEnumerable<PasswordCredential> credentials) =>
        credentials.Count(credential => PasswordCredentialFormat.Describe(credential).Kind != PasswordCredentialKind.IdentityV3);

    public static async Task<int> CountNonCurrentAsync(ScorecardDbContext context, CancellationToken cancellationToken = default)
    {
        // T-2 — written reason for IgnoreQueryFilters: the census runs at start-up, before any tenant; it reads only the two credential
        // columns of every user, describes them in memory and returns a single number — no row, id or organization leaves this method.
        var credentials = await context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(u => new PasswordCredential(u.PasswordHash, u.PasswordSalt))
            .ToListAsync(cancellationToken);
        return CountNonCurrent(credentials);
    }

    /// <summary>Writes the start-up line. A database that cannot be read yet (not migrated) is logged as such and never stops start-up.</summary>
    public static async Task LogAsync(IServiceProvider services, ILogger logger, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var count = await CountNonCurrentAsync(scope.ServiceProvider.GetRequiredService<ScorecardDbContext>(), cancellationToken);
            LogCount(logger, count);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogUnavailable(logger, exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} user credentials are not in the current format")]
    private static partial void LogCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User credential census could not run: {ExceptionType}")]
    private static partial void LogUnavailable(ILogger logger, string exceptionType);
}
