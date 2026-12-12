using Microsoft.Extensions.Configuration;

namespace CompanyScorecard.Persistence.Seeding;

/// <summary>
/// Seed passwords for the Development demo users. They come only from the environment (or .env),
/// never from the repository, obey the 10-character minimum of docs/security.md and are never the
/// .env.example placeholder — otherwise Development start-up stops with a clear message (spec 0005,
/// requirement 11).
/// </summary>
public sealed record DevelopmentSeedPasswords(string Owner, string Viewer)
{
    public const string OwnerKey = "SCORECARD_SEED_PASSWORD_OWNER";
    public const string ViewerKey = "SCORECARD_SEED_PASSWORD_VIEWER";
    public const int MinimumLength = 10;

    /// <summary>Marks the published placeholders of .env.example; a value containing it is never a real password.</summary>
    public const string PlaceholderMarker = "CHANGE_ME";

    public static DevelopmentSeedPasswords FromConfiguration(IConfiguration configuration) =>
        new(Read(configuration, OwnerKey), Read(configuration, ViewerKey));

    private static string Read(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException(
                $"Development start-up stopped: {key} is not set. Set it in the environment or in .env (see .env.example).");
        }

        if (value.Length < MinimumLength)
        {
            throw new InvalidOperationException(
                $"Development start-up stopped: {key} must be at least {MinimumLength} characters long (it has {value.Length}).");
        }

        if (value.Contains(PlaceholderMarker, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Development start-up stopped: {key} still holds the .env.example placeholder ({PlaceholderMarker}). Set your own password of at least {MinimumLength} characters.");
        }

        return value;
    }
}
