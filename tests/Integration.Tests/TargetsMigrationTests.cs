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
/// Spec 0016 schema: the <c>Targets</c> migration goes down and up cleanly (the organization survives), and the database
/// itself refuses a kuruş amount, a negative amount, an amount above ₺999.999.999, a month that is not a first day and a second
/// target for one month (the checks repeat the server rules, plan R3).
/// </summary>
[Trait("Category", "Integration")]
public class TargetsMigrationTests : IAsyncLifetime
{
    private const string MigrationName = "Targets";

    private readonly string _baseConnectionString = TestDatabaseSettings.BaseConnectionString();
    private readonly string _databaseName = $"scorecard_test_{Guid.NewGuid():N}";
    private readonly Guid _organization = Guid.CreateVersion7();
    private readonly Guid _header = Guid.CreateVersion7();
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
            $"INSERT INTO organizations (id, name, currency, time_zone, created_at) VALUES ('{_organization}', 'Hedef Kurum', 'TRY', 'Europe/Istanbul', now())");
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
    public async Task S2_DownThenUp_IsCleanAndKeepsTheOrganization()
    {
        await MigrateToLatestAsync();
        (await TableExistsAsync("targets")).ShouldBeTrue();
        (await TableExistsAsync("target_years")).ShouldBeTrue();

        await MigrateToAsync(MigrationBefore());
        (await TableExistsAsync("targets")).ShouldBeFalse();
        (await TableExistsAsync("target_years")).ShouldBeFalse();
        (await ScalarAsync<long>($"SELECT count(*) FROM organizations WHERE id = '{_organization}'")).ShouldBe(1);

        await MigrateToLatestAsync();
        (await TableExistsAsync("targets")).ShouldBeTrue();
    }

    [Theory]
    [InlineData("200000.50", "ck_targets_amount_range")]
    [InlineData("-50000", "ck_targets_amount_range")]
    [InlineData("1000000000", "ck_targets_amount_range")]
    public async Task S2_TheChecks_RefuseKurusNegativeAndAboveMaximum(string amount, string constraint)
    {
        await MigrateToLatestAsync();
        await ExecuteAsync(HeaderSql());

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(TargetSql("2026-10-01", amount)));
        exception.ConstraintName.ShouldBe(constraint);
    }

    [Fact]
    public async Task S2_TheChecks_AcceptZeroAndMaximum_RefuseNotFirstDayAndSecondTargetForOneMonth()
    {
        await MigrateToLatestAsync();
        await ExecuteAsync(HeaderSql());

        await ExecuteAsync(TargetSql("2026-10-01", "0"));
        await ExecuteAsync(TargetSql("2026-11-01", "999999999"));

        var notFirst = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(TargetSql("2026-12-15", "100")));
        notFirst.ConstraintName.ShouldBe("ck_targets_month_first_day");

        var duplicate = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(TargetSql("2026-10-01", "5")));
        duplicate.ConstraintName.ShouldBe("ix_targets_target_year_id_month");

        var secondHeader = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(HeaderSql(Guid.CreateVersion7())));
        secondHeader.ConstraintName.ShouldBe("ix_target_years_organization_id_metric_year");
    }

    private string HeaderSql(Guid? id = null) =>
        $"INSERT INTO target_years (id, organization_id, year, metric, created_at) VALUES ('{id ?? _header}', '{_organization}', 2026, 'COLLECTED_REVENUE', now())";

    private string TargetSql(string month, string amount) =>
        $"INSERT INTO targets (id, organization_id, target_year_id, month, amount, created_at) VALUES ('{Guid.CreateVersion7()}', '{_organization}', '{_header}', '{month}', {amount}, now())";

    /// <summary>The migration that precedes <c>Targets</c> — whatever lands before it.</summary>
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
