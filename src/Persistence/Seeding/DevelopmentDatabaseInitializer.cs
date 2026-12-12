using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Seeding.DemoTopUps;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CompanyScorecard.Persistence.Seeding;

public static class DevelopmentDatabaseInitializer
{
    /// <summary>
    /// Development start-up: checks the seed passwords first (a short or missing one stops start-up
    /// before the database is touched), then applies migrations and seeds the demo organizations,
    /// users, customers and — once per organization — a filled quote pipeline (spec 0006, A-1); seed users still holding a credential
    /// that is not in the current format get one from the seed password (spec 0017, requirement 14).
    /// </summary>
    public static async Task InitializeDevelopmentDatabaseAsync(
        this IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var passwords = DevelopmentSeedPasswords.FromConfiguration(configuration);

        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ScorecardDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
        var seeder = new DevelopmentDataSeeder(context, scope.ServiceProvider.GetRequiredService<IPasswordCredentialHasher>());
        await seeder.SeedAsync(passwords, cancellationToken);
        await seeder.RepairSeedCredentialsAsync(passwords, cancellationToken);
        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        await seeder.SeedDemoQuotesAsync(timeProvider, cancellationToken);

        // Later specs' demo data: every IDemoDataTopUp, once per organization (spec 0008). Nothing to edit here again.
        await DemoTopUpRunner.RunAllAsync(context, timeProvider, cancellationToken);
    }
}
