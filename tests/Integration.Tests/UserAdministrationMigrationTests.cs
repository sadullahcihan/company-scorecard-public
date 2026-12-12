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
/// Spec 0012 schema on a database holding users from before it: migrated to the migration just before
/// <c>UserAdministration</c>, users inserted, then migrated forward (and back and forward again).
/// </summary>
[Trait("Category", "Integration")]
public class UserAdministrationMigrationTests : IAsyncLifetime
{
    private const string MigrationName = "UserAdministration";

    private readonly string _baseConnectionString = TestDatabaseSettings.BaseConnectionString();
    private readonly string _databaseName = $"scorecard_test_{Guid.NewGuid():N}";
    private readonly Guid _organization = Guid.CreateVersion7();
    private readonly Guid _existing = Guid.CreateVersion7();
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
            $"INSERT INTO organizations (id, name, currency, time_zone, fiscal_year_start_month, created_at) VALUES ('{_organization}', 'Eski Kurum', 'TRY', 'Europe/Istanbul', 1, now())");
        await InsertUserAsync(_existing, "Eski.Kullanici@Test.Example");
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
    public async Task AC1_ExistingUser_BecomesActive_VersionOne_WithItsKey()
    {
        await MigrateToLatestAsync();

        await using var context = CreateContext();
        var user = await context.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Id == _existing, TestContext.Current.CancellationToken);
        user.Status.ShouldBe(UserStatus.Active);
        user.AccessVersion.ShouldBe(1);
        user.Email.ShouldBe("Eski.Kullanici@Test.Example");
        user.EmailKey.ShouldBe("eski.kullanici@test.example");
    }

    [Fact]
    public async Task AC4_UserAddedAfterMigration_IsRefusedWhenOnlyTheLetterCaseDiffers()
    {
        await MigrateToLatestAsync();

        var exception = await Should.ThrowAsync<PostgresException>(() => InsertUserAsync(Guid.CreateVersion7(), "eski.kullanici@test.example", "eski.kullanici@test.example"));
        exception.ConstraintName.ShouldBe("ix_users_email_key");
    }

    [Fact]
    public async Task AC4_TwoExistingAddressesDifferingOnlyInCase_MakeTheMigrationFailLoudly()
    {
        await InsertUserAsync(Guid.CreateVersion7(), "eski.kullanici@test.example");

        var exception = await Should.ThrowAsync<PostgresException>(MigrateToLatestAsync);
        exception.ConstraintName.ShouldBe("ix_users_email_key");
    }

    [Fact]
    public async Task AC1_DownThenUp_IsCleanAndKeepsTheUser()
    {
        await MigrateToLatestAsync();

        await MigrateToAsync(MigrationBefore());
        (await ColumnExistsAsync("email_key")).ShouldBeFalse();
        (await ColumnExistsAsync("status")).ShouldBeFalse();
        (await ColumnExistsAsync("access_version")).ShouldBeFalse();
        (await ScalarAsync<long>($"SELECT count(*) FROM users WHERE id = '{_existing}'")).ShouldBe(1);

        await MigrateToLatestAsync();
        (await ScalarAsync<string>($"SELECT email_key FROM users WHERE id = '{_existing}'")).ShouldBe("eski.kullanici@test.example");
        (await ScalarAsync<string>($"SELECT status FROM users WHERE id = '{_existing}'")).ShouldBe("Active");
    }

    private Task InsertUserAsync(Guid id, string email, string? key = null)
    {
        var emailKey = key is null ? string.Empty : $", '{key}'";
        var keyColumn = key is null ? string.Empty : ", email_key";
        return ExecuteAsync(
            $"INSERT INTO users (id, organization_id, email, full_name, password_hash, password_salt, role, created_at{keyColumn}) " +
            $"VALUES ('{id}', '{_organization}', '{email}', 'Kullanıcı', '\\x00', '\\x00', 'Owner', now(){emailKey})");
    }

    /// <summary>The migration that precedes <c>UserAdministration</c>.</summary>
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

    private async Task<bool> ColumnExistsAsync(string column) =>
        await ScalarAsync<long>($"SELECT count(*) FROM information_schema.columns WHERE table_name = 'users' AND column_name = '{column}'") == 1;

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
