using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Entities;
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
/// AC-11 (defaults) on a database holding spec 0009 data: migrated up to <c>JobsRevenue</c>, organizations inserted, then migrated
/// to the latest. The state before the migration is the test's input, so each test builds its own database.
/// </summary>
[Trait("Category", "Integration")]
public class ExpenseCategoryMigrationTests : IAsyncLifetime
{
    private static readonly string[] _defaults = ["Genel gider", "Kira", "Malzeme", "Personel", "Taşeron", "Ulaşım"];

    private readonly string _baseConnectionString = TestDatabaseSettings.BaseConnectionString();
    private readonly string _databaseName = $"scorecard_test_{Guid.NewGuid():N}";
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

        await using var context = CreateContext();
        await context.GetService<IMigrator>().MigrateAsync("JobsRevenue", TestContext.Current.CancellationToken);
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
    public async Task AC11_ExistingOrganizationsGetSix_RerunAddsNothing()
    {
        var first = await AddOrganizationBeforeMigrationAsync();
        var second = await AddOrganizationBeforeMigrationAsync();

        await MigrateToLatestAsync();

        (await NamesAsync(first)).ShouldBe(_defaults);
        (await NamesAsync(second)).ShouldBe(_defaults);
        var before = await IdsAsync();
        before.Count.ShouldBe(12);

        await ExecuteAsync("SELECT seed_default_expense_categories(id) FROM organizations;");
        await ExecuteAsync("SELECT seed_default_expense_categories(id) FROM organizations;");

        (await IdsAsync()).ShouldBe(before);
    }

    [Fact]
    public async Task AC11_NewOrganizationGetsSix()
    {
        await MigrateToLatestAsync();

        var created = Guid.CreateVersion7();
        await using (var context = CreateContext())
        {
            context.Organizations.Add(new Organization { Id = created, Name = $"Yeni {created:N}" });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await NamesAsync(created)).ShouldBe(_defaults);
    }

    [Fact]
    public async Task AC11_RerunSkipsNamesThatExistInAnyLetterCase_AndKeepsRenamedOnes()
    {
        var organizationId = await AddOrganizationBeforeMigrationAsync();
        await MigrateToLatestAsync();
        await ExecuteAsync($"UPDATE expense_categories SET name = 'TAŞERON' WHERE organization_id = '{organizationId}' AND name = 'Taşeron';");
        await ExecuteAsync($"UPDATE expense_categories SET name = 'Ofis' WHERE organization_id = '{organizationId}' AND name = 'Kira';");

        await ExecuteAsync($"SELECT seed_default_expense_categories('{organizationId}');");

        // "TAŞERON" counts as Taşeron (Turkish folding), so it is not added again; "Kira" was renamed away, so it comes back.
        (await NamesAsync(organizationId)).ShouldBe(["Genel gider", "Kira", "Malzeme", "Ofis", "Personel", "TAŞERON", "Ulaşım"]);
    }

    [Fact]
    public async Task AC11_DatabaseRefusesANameThatDiffersOnlyByTurkishCase()
    {
        var organizationId = await AddOrganizationBeforeMigrationAsync();
        await MigrateToLatestAsync();
        await ExecuteAsync($"INSERT INTO expense_categories (id, organization_id, name, created_at) VALUES (gen_random_uuid(), '{organizationId}', 'IŞIK', now());");

        var error = await Should.ThrowAsync<PostgresException>(() =>
            ExecuteAsync($"INSERT INTO expense_categories (id, organization_id, name, created_at) VALUES (gen_random_uuid(), '{organizationId}', 'ışık', now());"));

        error.SqlState.ShouldBe("23505");
        error.ConstraintName.ShouldBe("ux_expense_categories_organization_id_name_tr");
    }

    [Fact]
    public async Task AC11_TwoOrganizationsMayUseTheSameNames()
    {
        var first = await AddOrganizationBeforeMigrationAsync();
        var second = await AddOrganizationBeforeMigrationAsync();
        await MigrateToLatestAsync();

        (await NamesAsync(first)).ShouldBe(await NamesAsync(second));
    }

    private ScorecardDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ScorecardDbContext>().UseNpgsql(ConnectionString).Options, new NoUser(), TimeProvider.System);

    private async Task MigrateToLatestAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Inserts an organization by SQL: the model of the latest migration does not match the schema yet.</summary>
    private async Task<Guid> AddOrganizationBeforeMigrationAsync()
    {
        var id = Guid.CreateVersion7();
        await ExecuteAsync($"INSERT INTO organizations (id, name, currency, time_zone, created_at) VALUES ('{id}', 'Org {id:N}', 'TRY', 'Europe/Istanbul', now());");
        return id;
    }

    private async Task<List<string>> NamesAsync(Guid organizationId)
    {
        await using var context = CreateContext();
        var names = await context.ExpenseCategories.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrganizationId == organizationId)
            .Select(c => c.Name)
            .ToListAsync(TestContext.Current.CancellationToken);
        return names.Order(StringComparer.Ordinal).ToList();
    }

    private async Task<List<Guid>> IdsAsync()
    {
        await using var context = CreateContext();
        return await context.ExpenseCategories.IgnoreQueryFilters().AsNoTracking().OrderBy(c => c.Id).Select(c => c.Id).ToListAsync(TestContext.Current.CancellationToken);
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
