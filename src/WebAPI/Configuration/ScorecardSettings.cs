namespace CompanyScorecard.WebAPI.Configuration;

/// <summary>
/// Secrets and connection settings — only from environment variables (or .env in Development),
/// never from appsettings (docs/security.md). Missing or weak values stop start-up.
/// </summary>
public sealed record ScorecardSettings(string ConnectionString, string JwtSigningKey)
{
    public const string JwtKeyVariable = "SCORECARD_JWT_KEY";
    public const string DevelopmentDatabaseVariable = "SCORECARD_DEV_DB";
    public const string DatabaseVariable = "SCORECARD_DB";
    public const int MinimumJwtKeyLength = 32;

    /// <summary>Marks the published placeholders of .env.example; a value containing it is never a real secret.</summary>
    public const string PlaceholderMarker = "CHANGE_ME";

    public static ScorecardSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        var databaseVariable = environment.IsDevelopment() ? DevelopmentDatabaseVariable : DatabaseVariable;
        var connectionString = configuration[databaseVariable];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Start-up stopped: {databaseVariable} is not set. Set it in the environment or in .env (see .env.example).");
        }

        var jwtKey = configuration[JwtKeyVariable];
        if (string.IsNullOrEmpty(jwtKey) || jwtKey.Length < MinimumJwtKeyLength)
        {
            throw new InvalidOperationException(
                $"Start-up stopped: {JwtKeyVariable} must be set and at least {MinimumJwtKeyLength} characters long.");
        }

        if (jwtKey.Contains(PlaceholderMarker, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Start-up stopped: {JwtKeyVariable} still holds the .env.example placeholder ({PlaceholderMarker}). Set a random key of at least {MinimumJwtKeyLength} characters.");
        }

        return new ScorecardSettings(connectionString, jwtKey);
    }
}
