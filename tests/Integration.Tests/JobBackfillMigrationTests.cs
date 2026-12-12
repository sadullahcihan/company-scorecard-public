using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// AC-2 on a database holding spec 0006 data: migrated up to <c>QuotePipeline</c>, WON quotes inserted, then migrated to the
/// latest. Every test builds its own database (the state before the migration is the test's input).
/// </summary>
[Trait("Category", "Integration")]
public class JobBackfillMigrationTests : IAsyncLifetime
{
    private static readonly DateTimeOffset _base = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly string _baseConnectionString = TestDatabaseSettings.BaseConnectionString();
    private readonly string _databaseName = $"scorecard_test_{Guid.NewGuid():N}";
    private readonly Guid _organizationA = Guid.CreateVersion7();
    private readonly Guid _organizationB = Guid.CreateVersion7();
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
        await context.GetService<IMigrator>().MigrateAsync("QuotePipeline", TestContext.Current.CancellationToken);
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
    public async Task AC2_Migration_GivesEveryWonQuoteAJobInClosingOrder()
    {
        // Numbers follow history, not creation order: the quote closed first gets IS-001 (ties by quote number).
        var late = await SeedQuoteAsync(_organizationA, "TKF-2026-001", QuoteStatus.Won, closedAt: _base.AddDays(30), amount: 100000.50m, contract: 395000.00m);
        var early = await SeedQuoteAsync(_organizationA, "TKF-2026-002", QuoteStatus.Won, closedAt: _base.AddDays(10), amount: 250000m, contract: 250000m);
        var tieB = await SeedQuoteAsync(_organizationA, "TKF-2026-004", QuoteStatus.Won, closedAt: _base.AddDays(20), amount: 1m, contract: 1m);
        var tieA = await SeedQuoteAsync(_organizationA, "TKF-2026-003", QuoteStatus.Won, closedAt: _base.AddDays(20), amount: 2m, contract: 2m);
        var open = await SeedQuoteAsync(_organizationA, "TKF-2026-005", QuoteStatus.Sent, closedAt: null, amount: 9m, contract: null);
        var lost = await SeedQuoteAsync(_organizationA, "TKF-2026-006", QuoteStatus.Lost, closedAt: _base.AddDays(5), amount: 9m, contract: null);

        await MigrateToLatestAsync();

        var jobs = await JobsAsync();
        jobs.Select(j => (j.QuoteId, j.Number)).ShouldBe(
            [(early.Id, "IS-001"), (tieA.Id, "IS-002"), (tieB.Id, "IS-003"), (late.Id, "IS-004")],
            ignoreOrder: false);
        jobs.ShouldNotContain(j => j.QuoteId == open.Id || j.QuoteId == lost.Id);

        var job = jobs.Single(j => j.QuoteId == late.Id);
        job.Title.ShouldBe(late.Title);
        job.CustomerId.ShouldBe(late.CustomerId);
        job.ResponsibleUserId.ShouldBe(late.ResponsibleUserId);
        job.ContractAmount.ShouldBe(395000.00m); // the contract amount of the quote, not its latest amount
        job.PaymentTermDays.ShouldBe(30);
        job.CreatedAt.ShouldBe(_base.AddDays(30));
        job.LastChangedAt.ShouldBe(_base.AddDays(30));
        (await CounterAsync(_organizationA)).ShouldBe(4);
    }

    [Fact]
    public async Task AC2_SecondRun_ChangesNothing()
    {
        await SeedQuoteAsync(_organizationA, "TKF-2026-001", QuoteStatus.Won, _base.AddDays(1), 10m, 10m);
        await SeedQuoteAsync(_organizationB, "TKF-2026-001", QuoteStatus.Won, _base.AddDays(2), 20m, 20m);
        await MigrateToLatestAsync();
        var before = await SnapshotAsync();

        await ExecuteAsync(JobsBackfillSql.Script);
        await ExecuteAsync(JobsBackfillSql.Script);

        (await SnapshotAsync()).ShouldBe(before);

        // A quote that already has a job gets nothing; one that is won later gets the next number once.
        var later = await SeedQuoteAsync(_organizationA, "TKF-2026-002", QuoteStatus.Won, _base.AddDays(3), 30m, 30m);
        await ExecuteAsync(JobsBackfillSql.Script);
        await ExecuteAsync(JobsBackfillSql.Script);

        var jobs = await JobsAsync();
        jobs.Count(j => j.QuoteId == later.Id).ShouldBe(1);
        jobs.Single(j => j.QuoteId == later.Id).Number.ShouldBe("IS-002");
        jobs.Count.ShouldBe(3);
        (await EventsAsync()).Count.ShouldBe(3);
        (await CounterAsync(_organizationA)).ShouldBe(2);
    }

    [Fact]
    public async Task AC2_OrganizationsAreNumberedIndependently()
    {
        await SeedQuoteAsync(_organizationA, "TKF-2026-001", QuoteStatus.Won, _base.AddDays(1), 10m, 10m);
        await SeedQuoteAsync(_organizationA, "TKF-2026-002", QuoteStatus.Won, _base.AddDays(2), 10m, 10m);
        await SeedQuoteAsync(_organizationA, "TKF-2026-003", QuoteStatus.Won, _base.AddDays(3), 10m, 10m);
        var firstOfB = await SeedQuoteAsync(_organizationB, "TKF-2026-001", QuoteStatus.Won, _base.AddDays(1), 20m, 20m);
        var secondOfB = await SeedQuoteAsync(_organizationB, "TKF-2026-002", QuoteStatus.Won, _base.AddDays(2), 20m, 20m);

        await MigrateToLatestAsync();

        var jobs = await JobsAsync();
        jobs.Where(j => j.OrganizationId == _organizationA).Select(j => j.Number).ShouldBe(["IS-001", "IS-002", "IS-003"]);
        jobs.Where(j => j.OrganizationId == _organizationB).Select(j => (j.QuoteId, j.Number)).ShouldBe([(firstOfB.Id, "IS-001"), (secondOfB.Id, "IS-002")]);
        (await CounterAsync(_organizationA)).ShouldBe(3);
        (await CounterAsync(_organizationB)).ShouldBe(2);
    }

    [Fact]
    public async Task AC2_BackfillEvent_HasNoActor()
    {
        var won = await SeedQuoteAsync(_organizationA, "TKF-2026-001", QuoteStatus.Won, _base.AddDays(7), 10m, 12345.67m);

        await MigrateToLatestAsync();

        var job = (await JobsAsync()).Single();
        var events = await EventsAsync();
        var created = events.ShouldHaveSingleItem();
        created.EntityType.ShouldBe("Job");
        created.EntityId.ShouldBe(job.Id);
        created.Event.ShouldBe("JobCreated");
        created.ActorUserId.ShouldBeNull();
        created.CreatedAt.ShouldBe(_base.AddDays(7));
        created.OrganizationId.ShouldBe(_organizationA);
        created.Detail.ShouldBe($"job=IS-001; quote={won.Number}; amount=12345.67");
    }

    private ScorecardDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ScorecardDbContext>().UseNpgsql(ConnectionString).Options, new NoUser(), TimeProvider.System);

    private async Task MigrateToLatestAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Quote> SeedQuoteAsync(Guid organizationId, string number, QuoteStatus status, DateTimeOffset? closedAt, decimal amount, decimal? contract)
    {
        await using var context = CreateContext();
        if (!await context.Organizations.AnyAsync(o => o.Id == organizationId, TestContext.Current.CancellationToken))
        {
            // Raw SQL: the current model has columns (spec 0011) that this older schema does not have yet.
            await ExecuteAsync($"INSERT INTO organizations (id, name, currency, time_zone, created_at) VALUES ('{organizationId}', 'Org {organizationId:N}', 'TRY', 'Europe/Istanbul', now())");
        }

        var customer = await context.Customers.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.OrganizationId == organizationId, TestContext.Current.CancellationToken);
        if (customer is null)
        {
            customer = new Customer { Id = Guid.CreateVersion7(), OrganizationId = organizationId, Title = $"Müşteri {organizationId:N}" };
            context.Customers.Add(customer);
        }

        // Raw SQL again: the current model's users have columns (spec 0012) that this older schema does not have yet.
        var userId = await UserIdOfAsync(organizationId);
        if (userId is null)
        {
            userId = Guid.CreateVersion7();
            await ExecuteAsync(
                $"INSERT INTO users (id, organization_id, email, full_name, password_hash, password_salt, role, created_at) " +
                $"VALUES ('{userId}', '{organizationId}', 'u-{organizationId:N}@test', 'Test', decode('00', 'hex'), decode('00', 'hex'), 'Owner', now())");
        }

        var quote = new Quote
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organizationId,
            Number = number,
            Year = 2026,
            CustomerId = customer.Id,
            ResponsibleUserId = userId.Value,
            Title = $"Teklif {number}",
            Status = status,
            Amount = amount,
            ValidUntil = new DateOnly(2026, 12, 31),
            ClosedAt = closedAt,
            ClosedByUserId = closedAt is null ? null : userId,
            ContractAmount = contract,
            CreatedAt = _base,
            LastChangedAt = closedAt ?? _base,
        };
        context.Quotes.Add(quote);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return quote;
    }

    private async Task<Guid?> UserIdOfAsync(Guid organizationId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand($"SELECT id FROM users WHERE organization_id = '{organizationId}' LIMIT 1", connection);
        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken) as Guid?;
    }

    private async Task<List<Job>> JobsAsync()
    {
        await using var context = CreateContext();
        return (await context.Jobs.IgnoreQueryFilters().AsNoTracking().ToListAsync(TestContext.Current.CancellationToken))
            .OrderBy(j => j.OrganizationId).ThenBy(j => j.Number, StringComparer.Ordinal).ToList();
    }

    private async Task<List<EventLog>> EventsAsync()
    {
        await using var context = CreateContext();
        return await context.EventLogs.IgnoreQueryFilters().AsNoTracking().Where(e => e.EntityType == "Job").ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> CounterAsync(Guid organizationId)
    {
        await using var context = CreateContext();
        return await context.JobNumberCounters.IgnoreQueryFilters().Where(c => c.OrganizationId == organizationId).Select(c => c.LastNumber).SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Everything the backfill writes, in a comparable form.</summary>
    private async Task<string> SnapshotAsync()
    {
        var jobs = await JobsAsync();
        var events = (await EventsAsync()).OrderBy(e => e.EntityId).ToList();
        var counters = new List<string>();
        foreach (var organizationId in new[] { _organizationA, _organizationB }.Order())
        {
            counters.Add($"{organizationId}:{await CounterAsync(organizationId)}");
        }

        return string.Join('|', jobs.Select(j => $"{j.Id}/{j.Number}/{j.ContractAmount}/{j.CreatedAt:O}"))
            + "#" + string.Join('|', events.Select(e => $"{e.Id}/{e.EntityId}/{e.Detail}"))
            + "#" + string.Join('|', counters);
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
