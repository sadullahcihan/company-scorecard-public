using System.Net;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0017, requirement 14 and AC-12: in Development a seed user's non-current credential is replaced from the seed password (only
/// there, only seed users, idempotent); every environment logs the count of non-current credentials at start-up.
/// </summary>
[Trait("Category", "Integration")]
public class SeedCredentialRepairTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC12_DevSeedLegacy_RepairedAndSignsIn()
    {
        var ownerId = await factory.UserIdAsync(SeededUsers.KuzeyFinance);
        await SetCredentialAsync(ownerId, AccountApi.LegacyShapeOf(factory.ViewerPassword));
        await (await factory.CreateClient().SignInAsync(SeededUsers.KuzeyFinance, factory.ViewerPassword)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        (await RepairAsync()).ShouldBe(1);

        var repaired = await UpgradeFixture.CredentialOfAsync(factory, ownerId);
        var info = PasswordCredentialFormat.Describe(repaired);
        (info.Kind, info.IterationCount).ShouldBe((PasswordCredentialKind.IdentityV3, PasswordHashing.CurrentIterationCount));
        repaired.Salt.ShouldBeEmpty();
        (await factory.CreateClient().SignInAsync(SeededUsers.KuzeyFinance, factory.ViewerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC12_CurrentSeedUsers_ByteIdentical_SecondStart_RewritesNothing()
    {
        var legacyId = await factory.UserIdAsync(SeededUsers.BoreasSales);
        await SetCredentialAsync(legacyId, AccountApi.LegacyShapeOf(factory.OwnerPassword));
        var before = await UpgradeFixture.AllUsersAsync(factory);

        (await RepairAsync()).ShouldBe(1);

        var after = await UpgradeFixture.AllUsersAsync(factory);
        after.Count.ShouldBe(before.Count);
        after.Where(row => !row.SameAs(before.Single(old => old.Id == row.Id))).Select(row => row.Id).ShouldBe([legacyId], "only the legacy seed user");
        var row = after.Single(r => r.Id == legacyId);
        var old = before.Single(r => r.Id == legacyId);
        (row.Email, row.FullName, row.Role, row.OrganizationId).ShouldBe((old.Email, old.FullName, old.Role, old.OrganizationId));

        (await RepairAsync()).ShouldBe(0, "a second start finds nothing to do");
        var again = await UpgradeFixture.AllUsersAsync(factory);
        again.ShouldAllBe(r => r.SameAs(after.Single(a => a.Id == r.Id)));
    }

    [Fact]
    public async Task AC12_NonSeedAndNonDevelopment_NeverRewritten()
    {
        var organization = await factory.CreateOrganizationAsync("repair-nonseed");
        var legacy = AccountApi.LegacyShapeOf(factory.OwnerPassword);
        var nonSeed = await UpgradeFixture.AddUserAsync(factory, organization, Role.Sales, legacy);
        var seedId = await factory.UserIdAsync(SeededUsers.KuzeyViewer);
        var seedLegacy = AccountApi.LegacyShapeOf(factory.ViewerPassword);
        await SetCredentialAsync(seedId, seedLegacy);

        // Outside Development (this host is "Testing"): starting the API and signing in rewrites no credential.
        using (var host = factory.WithWebHostBuilder(_ => { }))
        {
            await (await host.CreateClient().SignInAsync(SeededUsers.KuzeyViewer, factory.ViewerPassword)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        var seedAfterStart = await UpgradeFixture.CredentialOfAsync(factory, seedId);
        seedAfterStart.Hash.ShouldBe(seedLegacy.Hash);
        seedAfterStart.Salt.ShouldBe(seedLegacy.Salt);

        // The Development repair touches only the seeder's own users.
        await RepairAsync();
        var nonSeedAfter = await UpgradeFixture.CredentialOfAsync(factory, nonSeed.Id);
        nonSeedAfter.Hash.ShouldBe(legacy.Hash);
        nonSeedAfter.Salt.ShouldBe(legacy.Salt);
    }

    [Fact]
    public async Task AC12_StartupLine_CountOnly()
    {
        var organization = await factory.CreateOrganizationAsync("repair-census");
        var legacy = AccountApi.LegacyShapeOf(factory.OwnerPassword);
        var user = await UpgradeFixture.AddUserAsync(factory, organization, Role.Sales, legacy);
        var expected = await factory.QueryDatabaseAsync(context => CredentialCensus.CountNonCurrentAsync(context, Ct));
        expected.ShouldBeGreaterThanOrEqualTo(1);

        var line = await StartupLineAsync();
        line.ShouldBe($"{expected} user credentials are not in the current format");
        line.ShouldNotContain(user.Id.ToString());
        line.ShouldNotContain("@");
        line.ShouldNotContain(Convert.ToHexString(legacy.Hash), Case.Insensitive);
        line.ShouldNotContain(Convert.ToBase64String(legacy.Hash));

        await SetCredentialAsync(user.Id, factory.Hasher.Create(factory.OwnerPassword));
        (await StartupLineAsync()).ShouldBe($"{expected - 1} user credentials are not in the current format");
    }

    private async Task<string> StartupLineAsync()
    {
        var logs = new CapturingLoggerProvider();
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        _ = host.Services; // starts the host
        return logs.Entries.Where(e => e.Message.EndsWith("user credentials are not in the current format", StringComparison.Ordinal))
            .ShouldHaveSingleItem().Message;
    }

    private Task<int> RepairAsync() =>
        factory.QueryDatabaseAsync(context =>
            new DevelopmentDataSeeder(context, factory.Hasher).RepairSeedCredentialsAsync(new DevelopmentSeedPasswords(factory.OwnerPassword, factory.ViewerPassword), Ct));

    private Task SetCredentialAsync(Guid userId, PasswordCredential credential) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var user = await context.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == userId, Ct);
            user.PasswordHash = credential.Hash;
            user.PasswordSalt = credential.Salt;
            await context.SaveChangesAsync(Ct);
            return 0;
        });
}
