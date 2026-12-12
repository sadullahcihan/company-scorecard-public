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
/// AC-1 on a database holding organizations from before spec 0011: migrated to the migration just before
/// <c>OrganizationSettings</c>, an organization inserted, then migrated forward (and back and forward again).
/// </summary>
[Trait("Category", "Integration")]
public class OrganizationSettingsMigrationTests : IAsyncLifetime
{
    private const string MigrationName = "OrganizationSettings";

    private readonly string _baseConnectionString = TestDatabaseSettings.BaseConnectionString();
    private readonly string _databaseName = $"scorecard_test_{Guid.NewGuid():N}";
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
            $"INSERT INTO organizations (id, name, currency, time_zone, created_at) VALUES ('{_existing}', 'Eski Kurum', 'TRY', 'Europe/Istanbul', now())");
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
    public async Task AC1_ExistingOrganization_GetsOcakOnMigration()
    {
        await MigrateToLatestAsync();

        (await MonthOfAsync(_existing)).ShouldBe(1);
        await using var context = CreateContext();
        var organization = await context.Organizations.AsNoTracking().SingleAsync(o => o.Id == _existing, TestContext.Current.CancellationToken);
        organization.Name.ShouldBe("Eski Kurum");
        organization.FiscalYearStartMonth.ShouldBe(1);
    }

    [Fact]
    public async Task AC1_OrganizationAddedAfterMigration_GetsOcak_AndMonthOutsideOneToTwelveIsRefused()
    {
        await MigrateToLatestAsync();

        var fresh = Guid.CreateVersion7();
        await ExecuteAsync($"INSERT INTO organizations (id, name, currency, time_zone, created_at) VALUES ('{fresh}', 'Yeni Kurum', 'TRY', 'Europe/Istanbul', now())");
        (await MonthOfAsync(fresh)).ShouldBe(1);

        foreach (var month in new[] { 0, 13 })
        {
            var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync($"UPDATE organizations SET fiscal_year_start_month = {month} WHERE id = '{fresh}'"));
            exception.ConstraintName.ShouldBe("ck_organizations_fiscal_year_start_month");
        }
    }

    [Fact]
    public async Task AC1_DownThenUp_IsCleanAndKeepsTheOrganization()
    {
        await MigrateToLatestAsync();
        await ExecuteAsync($"UPDATE organizations SET fiscal_year_start_month = 4 WHERE id = '{_existing}'");

        await MigrateToAsync(MigrationBefore());
        (await ColumnExistsAsync("fiscal_year_start_month")).ShouldBeFalse();
        (await ExistsAsync(_existing)).ShouldBeTrue();

        await MigrateToLatestAsync();
        (await ColumnExistsAsync("fiscal_year_start_month")).ShouldBeTrue();
        (await MonthOfAsync(_existing)).ShouldBe(1);
    }

    /// <summary>The migration that precedes <c>OrganizationSettings</c> — whatever lands before it (0009, 0010, …).</summary>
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

    private async Task<int> MonthOfAsync(Guid id) => await ScalarAsync<int>($"SELECT fiscal_year_start_month FROM organizations WHERE id = '{id}'");

    private async Task<bool> ExistsAsync(Guid id) => await ScalarAsync<long>($"SELECT count(*) FROM organizations WHERE id = '{id}'") == 1;

    private async Task<bool> ColumnExistsAsync(string column) =>
        await ScalarAsync<long>($"SELECT count(*) FROM information_schema.columns WHERE table_name = 'organizations' AND column_name = '{column}'") == 1;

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
