using System.Security.Cryptography;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>
/// The API on a fresh PostgreSQL database per test class: creates scorecard_test_&lt;guid&gt;, applies the
/// migrations, seeds the two demo organizations with test-only passwords, and drops the database on
/// dispose (docs/testing.md, Resource hygiene 5). The clock is a FakeTimeProvider.
/// </summary>
public sealed class ScorecardApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset StartTime = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly string _baseConnectionString = TestDatabaseSettings.BaseConnectionString();
    private readonly string _databaseName = $"scorecard_test_{Guid.NewGuid():N}";
    private bool _databaseCreated;

    public SettableClock Clock { get; } = new(StartTime);

    /// <summary>Seed passwords for this run only (≥ 10 characters, never stored anywhere).</summary>
    public string OwnerPassword { get; } = "owner-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));

    public string ViewerPassword { get; } = "viewer-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));

    /// <summary>The app's own password hasher — what every fixture credential is created with (spec 0013, CB-1).</summary>
    public IPasswordCredentialHasher Hasher => Services.GetRequiredService<IPasswordCredentialHasher>();

    public string ConnectionString => new NpgsqlConnectionStringBuilder(_baseConnectionString) { Database = _databaseName }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await using (var connection = new NpgsqlConnection(AdminConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{_databaseName}\"", connection);
            await command.ExecuteNonQueryAsync();
            _databaseCreated = true;
        }

        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScorecardDbContext>();
        await context.Database.MigrateAsync();
        await new DevelopmentDataSeeder(context, Hasher).SeedAsync(new DevelopmentSeedPasswords(OwnerPassword, ViewerPassword));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (!_databaseCreated)
        {
            return;
        }

        await TestDatabase.DropAsync(AdminConnectionString(), _databaseName);
    }

    /// <summary>Direct database access for assertions, bypassing the API and the tenant filter.</summary>
    public async Task<T> QueryDatabaseAsync<T>(Func<ScorecardDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScorecardDbContext>();
        return await query(context);
    }

    public Task<List<Customer>> CustomersOfAsync(string organizationName) =>
        QueryDatabaseAsync(context =>
            (from customer in context.Customers.IgnoreQueryFilters().AsNoTracking()
             join organization in context.Organizations on customer.OrganizationId equals organization.Id
             where organization.Name == organizationName
             select customer).ToListAsync());

    public Task<Guid> UserIdAsync(string email) =>
        QueryDatabaseAsync(context => context.Users.IgnoreQueryFilters().Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    public Task<Guid> OrganizationIdAsync(string organizationName) =>
        QueryDatabaseAsync(context => context.Organizations.Where(o => o.Name == organizationName).Select(o => o.Id).SingleAsync());

    public Task<List<Quote>> QuotesOfAsync(string organizationName) =>
        QueryDatabaseAsync(context =>
            (from quote in context.Quotes.IgnoreQueryFilters().AsNoTracking()
             join organization in context.Organizations on quote.OrganizationId equals organization.Id
             where organization.Name == organizationName
             select quote).ToListAsync());

    public Task<List<QuoteRevision>> RevisionsOfAsync(Guid quoteId) =>
        QueryDatabaseAsync(context =>
            context.QuoteRevisions.IgnoreQueryFilters().AsNoTracking().Where(r => r.QuoteId == quoteId).OrderBy(r => r.Number).ToListAsync());

    public Task<List<EventLog>> EventsOfAsync(Guid quoteId) =>
        QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().AsNoTracking().Where(e => e.EntityId == quoteId).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("SCORECARD_DB", ConnectionString);
        builder.UseSetting("SCORECARD_JWT_KEY", Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IStartupFilter, ClientAddressStartupFilter>();
        });
    }

    private string AdminConnectionString() =>
        new NpgsqlConnectionStringBuilder(_baseConnectionString) { Database = "postgres", Pooling = false }.ConnectionString;
}
