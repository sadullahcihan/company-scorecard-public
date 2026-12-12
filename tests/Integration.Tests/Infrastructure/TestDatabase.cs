using Npgsql;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>
/// Teardown of a throwaway test database. A plain DROP ... WITH (FORCE) intermittently fails with 42501
/// ("permission denied to terminate process") when a session of another role (autovacuum/analyze on the
/// freshly seeded database) is still attached, so connections are blocked, own sessions are terminated and
/// the drop is retried. A final failure is swallowed: a leftover database carries a unique name and must
/// never fail a run.
/// </summary>
internal static class TestDatabase
{
    private const int Attempts = 6;

    public static async Task DropAsync(string adminConnectionString, string databaseName)
    {
        NpgsqlConnection.ClearAllPools();
        var quoted = "\"" + databaseName.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        try
        {
            await using var connection = new NpgsqlConnection(adminConnectionString);
            await connection.OpenAsync();

            await TryExecuteAsync(connection, $"ALTER DATABASE {quoted} WITH ALLOW_CONNECTIONS false");

            for (var attempt = 1; attempt <= Attempts; attempt++)
            {
                await TryExecuteAsync(
                    connection,
                    $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{databaseName.Replace("'", "''", StringComparison.Ordinal)}' AND pid <> pg_backend_pid()");

                try
                {
                    await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {quoted} WITH (FORCE)", connection);
                    await drop.ExecuteNonQueryAsync();
                    return;
                }
                catch (PostgresException exception) when (exception.SqlState is "42501" or "55006" && attempt < Attempts)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt));
                }
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Test database {databaseName} was not dropped (left behind, unique name): {exception.Message}");
        }
    }

    private static async Task TryExecuteAsync(NpgsqlConnection connection, string sql)
    {
        try
        {
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }
        catch (Exception)
        {
            // Best effort: the drop below decides.
        }
    }
}
