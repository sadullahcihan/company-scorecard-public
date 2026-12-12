using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0017 schema (plan S3): the <c>SignInSecurity</c> migration goes down and up cleanly, every user that exists when it runs is
/// not required to change the password (Q8, AC-5), and the throttle table stores only a 32-byte key hash.
/// </summary>
[Trait("Category", "Integration")]
public class SignInSecurityMigrationTests : IAsyncLifetime
{
    private const string MigrationName = "SignInSecurity";

    private readonly string _baseConnectionString = TestDatabaseSettings.BaseConnectionString();
    private readonly string _databaseName = $"scorecard_test_{Guid.NewGuid():N}";
    private readonly Guid _organization = Guid.CreateVersion7();
    private readonly Guid _user = Guid.CreateVersion7();
    private bool _created;

    private string ConnectionString => new NpgsqlConnectionStringBuilder(_baseConnectionString) { Database = _databaseName }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await using (var connection = new NpgsqlConnection(AdminConnectionString()))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{_databaseName}\"", connection);
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            _created = true;
        }

        await MigrateToAsync(MigrationBefore());
        await ExecuteAsync(
            $"INSERT INTO organizations (id, name, currency, time_zone, created_at) VALUES ('{_organization}', 'Giris Kurum', 'TRY', 'Europe/Istanbul', now())");
        await ExecuteAsync(
            "INSERT INTO users (id, organization_id, email, email_key, full_name, password_hash, password_salt, role, created_at) " +
            $"VALUES ('{_user}', '{_organization}', 'var@giris.test', 'var@giris.test', 'Var Olan', decode('01', 'hex'), decode('', 'hex'), 'Sales', now())");
    }

    public async ValueTask DisposeAsync()
    {
        if (!_created)
        {
            return;
        }

        await TestDatabase.DropAsync(AdminConnectionString(), _databaseName);
    }

    [Fact]
    public async Task S3_DownThenUp_IsCleanAndKeepsTheUser()
    {
        await MigrateToLatestAsync();
        (await TableExistsAsync("sign_in_throttles")).ShouldBeTrue();
        (await ColumnExistsAsync("users", "password_change_required")).ShouldBeTrue();

        await MigrateToAsync(MigrationBefore());
        (await TableExistsAsync("sign_in_throttles")).ShouldBeFalse();
        (await ColumnExistsAsync("users", "password_change_required")).ShouldBeFalse();
        (await ScalarAsync<long>($"SELECT count(*) FROM users WHERE id = '{_user}'")).ShouldBe(1);

        await MigrateToLatestAsync();
        (await TableExistsAsync("sign_in_throttles")).ShouldBeTrue();
    }

    [Fact]
    public async Task AC5_ExistingUsers_NotRequired()
    {
        await MigrateToLatestAsync();

        (await ScalarAsync<bool>($"SELECT password_change_required FROM users WHERE id = '{_user}'")).ShouldBeFalse();
    }

    [Fact]
    public async Task S3_Throttle_RefusesAKeyThatIsNotA32ByteHash()
    {
        await MigrateToLatestAsync();

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            ExecuteAsync("INSERT INTO sign_in_throttles (key_hash, failures, updated_at) VALUES (convert_to('ceren@boreas.example', 'UTF8'), '{}', now())"));
        exception.ConstraintName.ShouldBe("ck_sign_in_throttles_key_hash_length");
    }

    private async Task<bool> ColumnExistsAsync(string table, string column) =>
        await ScalarAsync<long>($"SELECT count(*) FROM information_schema.columns WHERE table_name = '{table}' AND column_name = '{column}'") == 1;

    /// <summary>The migration that precedes <c>SignInSecurity</c> — whatever lands before it.</summary>
    private string MigrationBefore()
    {
        using var context = CreateContext();
        var migrations = context.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var index = migrations.FindIndex(m => m.EndsWith("_" + MigrationName, StringComparison.Ordinal));
        index.ShouldBeGreaterThan(0);
        return migrations[index - 1];
    }

    private async Task MigrateToAsync(string migration)
    {
        await using var context = CreateContext();
        await context.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);
    }

    private async Task MigrateToLatestAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    private ScorecardDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ScorecardDbContext>().UseNpgsql(ConnectionString).Options, new NoUser(), TimeProvider.System);

    private async Task<bool> TableExistsAsync(string table) =>
        await ScalarAsync<long>($"SELECT count(*) FROM information_schema.tables WHERE table_name = '{table}'") == 1;

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private string AdminConnectionString() =>
        new NpgsqlConnectionStringBuilder(_baseConnectionString) { Database = "postgres", Pooling = false }.ConnectionString;

    private sealed class NoUser : ICurrentUser
    {
        public bool IsAuthenticated => false;

        public Guid? UserId => null;

        public Guid? OrganizationId => null;

        public Role? Role => null;

        public int? AccessVersion => null;
    }
}
