namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>
/// SCORECARD_TEST_DB from the environment or, failing that, the repository's gitignored .env
/// (docs/testing.md, Integration database). A login that may CREATE/DROP databases; no database name.
/// </summary>
internal static class TestDatabaseSettings
{
    public const string Variable = "SCORECARD_TEST_DB";

    public static string BaseConnectionString()
    {
        var value = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(value))
        {
            value = ReadFromDotEnv();
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"{Variable} is not set. Set it in the environment or in .env (see .env.example) — integration tests need the local PostgreSQL 17.");
        }

        return value;
    }

    private static string? ReadFromDotEnv()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, ".env");
            if (!File.Exists(path))
            {
                continue;
            }

            foreach (var rawLine in File.ReadLines(path))
            {
                var line = rawLine.Trim();
                if (line.StartsWith(Variable + "=", StringComparison.Ordinal))
                {
                    return line[(Variable.Length + 1)..].Trim().Trim('"');
                }
            }

            return null;
        }

        return null;
    }
}
