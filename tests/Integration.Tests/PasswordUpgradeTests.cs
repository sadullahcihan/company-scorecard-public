using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Spec 0013 CB-3, CB-4, PB-4: rehash-on-login, atomically, for the user's own row only. Since spec 0017 (requirement 13) only a
/// lower-cost current-format credential is upgraded; the legacy cases moved to <see cref="LegacyCredentialTests"/>.
/// </summary>
[Trait("Category", "Integration")]
public class PasswordUpgradeTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Password = "Gecis-sifresi-2026";

    [Theory]
    [InlineData(Role.Owner)]
    [InlineData(Role.Sales)]
    [InlineData(Role.Finance)]
    [InlineData(Role.Viewer)]
    public async Task AC11_V3At100k_StillUpgraded(Role role)
    {
        // Spec 0017 AC-11 (replaces CB3_LegacyUser_EveryRole_*): the lower-cost upgrade of spec 0013 CB-3 stays, for every role.
        var organization = await factory.CreateOrganizationAsync("upgrade-v3-role");
        var user = await UpgradeFixture.AddUserAsync(factory, organization, role, TestCredentials.V3At(Password, 100_000));

        var response = await SignInAsync(user.Email, Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ShouldBe(["accessToken", "expiresAt"]);
        var upgraded = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        AssertCurrentFormat(upgraded);
        factory.Hasher.Verify(upgraded, Password).ShouldBe(PasswordCheck.Success);
        (await SignInAsync(user.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var again = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        again.Hash.ShouldBe(upgraded.Hash, "the second sign-in does not rewrite it");
        again.Salt.ShouldBe(upgraded.Salt);
    }

    [Fact]
    public async Task CB3_V3At100000_SignsIn_IsUpgradedToCurrent()
    {
        var organization = await factory.CreateOrganizationAsync("upgrade-v3");
        var user = await UpgradeFixture.AddUserAsync(factory, organization, Role.Sales, TestCredentials.V3At(Password, 100_000));

        (await SignInAsync(user.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var upgraded = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        AssertCurrentFormat(upgraded);
        (await SignInAsync(user.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    // Spec 0017: the legacy row of this theory moved to LegacyCredentialTests.
    [Fact]
    public async Task CB3_WrongPassword_LeavesCredentialByteIdentical()
    {
        var organization = await factory.CreateOrganizationAsync("upgrade-wrong");
        var credential = TestCredentials.V3At(Password, 100_000);
        var user = await UpgradeFixture.AddUserAsync(factory, organization, Role.Owner, credential);

        var response = await SignInAsync(user.Email, Password + "x");

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        var after = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        after.Hash.ShouldBe(credential.Hash);
        after.Salt.ShouldBe(credential.Salt);
    }

    [Fact]
    public async Task CB3_CurrentCredential_IsNotRewritten()
    {
        var organization = await factory.CreateOrganizationAsync("upgrade-current");
        var before = await UpgradeFixture.CredentialOfAsync(factory, organization.OwnerId);

        (await SignInAsync(organization.OwnerEmail, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = await UpgradeFixture.CredentialOfAsync(factory, organization.OwnerId);
        after.Hash.ShouldBe(before.Hash);
        after.Salt.ShouldBe(before.Salt);
    }

    [Fact]
    public async Task CB4_FailedUpgradeSave_SignInSucceeds_OldStaysValid_NextSignInUpgrades()
    {
        var organization = await factory.CreateOrganizationAsync("upgrade-fail");
        var old = TestCredentials.V3At(Password, 100_000);
        var user = await UpgradeFixture.AddUserAsync(factory, organization, Role.Finance, old);
        var logs = new CapturingLoggerProvider();
        var logged = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

        await using (await UpgradeFixture.RefuseCredentialUpdatesAsync(factory, user.Id))
        {
            var response = await SignInAsync(logged, user.Email, Password);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await response.ReadJsonAsync()).GetProperty("accessToken").GetString().ShouldNotBeNullOrWhiteSpace();
            var stored = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
            stored.Hash.ShouldBe(old.Hash, "the whole old credential, not a mix");
            stored.Salt.ShouldBe(old.Salt);
            logs.Entries.ShouldContain(e => e.Level == LogLevel.Warning && e.Message.StartsWith("Password credential upgrade failed for user", StringComparison.Ordinal));
        }

        (await SignInAsync(logged, user.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertCurrentFormat(await UpgradeFixture.CredentialOfAsync(factory, user.Id));
    }

    [Fact]
    public async Task CB4_TwoParallelSignIns_BothSucceed_OneValidCurrentCredential()
    {
        var organization = await factory.CreateOrganizationAsync("upgrade-parallel");
        var user = await UpgradeFixture.AddUserAsync(factory, organization, Role.Owner, TestCredentials.V3At(Password, 100_000));

        var responses = await Task.WhenAll(SignInAsync(user.Email, Password), SignInAsync(user.Email, Password));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK);
        var stored = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        AssertCurrentFormat(stored);
        factory.Hasher.Verify(stored, Password).ShouldBe(PasswordCheck.Success);
        (await SignInAsync(user.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PB4_Upgrade_ChangesOnlyOwnCredential_OtherUsersAndOrganizationsByteIdentical()
    {
        var first = await factory.CreateOrganizationAsync("pb4-a");
        var second = await factory.CreateOrganizationAsync("pb4-b");
        var lowerCostA = await UpgradeFixture.AddUserAsync(factory, first, Role.Sales, TestCredentials.V3At(Password, 100_000));
        var lowerCostB = await UpgradeFixture.AddUserAsync(factory, second, Role.Sales, TestCredentials.V3At(Password, 100_000));
        var before = await UpgradeFixture.AllUsersAsync(factory);

        (await SignInAsync(lowerCostA.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var after = await UpgradeFixture.AllUsersAsync(factory);
        after.Count.ShouldBe(before.Count);
        var changed = after.Where(a => !before.Single(b => b.Id == a.Id).SameAs(a)).ToList();
        changed.Select(c => c.Id).ShouldBe([lowerCostA.Id], "exactly one row, the signing-in user's, changes");
        var oldRow = before.Single(b => b.Id == lowerCostA.Id);
        var newRow = after.Single(a => a.Id == lowerCostA.Id);
        (newRow.Email, newRow.FullName, newRow.Role, newRow.OrganizationId).ShouldBe((oldRow.Email, oldRow.FullName, oldRow.Role, oldRow.OrganizationId));
        after.Single(a => a.Id == lowerCostB.Id).SameAs(before.Single(b => b.Id == lowerCostB.Id)).ShouldBeTrue("another organization's lower-cost user stays as it was");
    }

    [Fact]
    public async Task CB4_CompareAndSwap_StaleExpectedHash_ReturnsFalse_RowByteIdentical_CorrectHash_ReturnsTrue()
    {
        var organization = await factory.CreateOrganizationAsync("cas");
        var original = TestCredentials.V3At(Password, 100_000);
        var user = await UpgradeFixture.AddUserAsync(factory, organization, Role.Sales, original);
        var winner = factory.Hasher.Create(Password + "-winner");
        var loser = factory.Hasher.Create(Password + "-loser");

        // another request changed the row after this one read it
        (await ReplaceAsync(user.Id, original.Hash, winner)).ShouldBeTrue();
        var afterWinner = await UpgradeFixture.AllUsersAsync(factory);

        (await ReplaceAsync(user.Id, original.Hash, loser)).ShouldBeFalse("the expected hash is stale");

        var afterStale = await UpgradeFixture.AllUsersAsync(factory);
        afterStale.Count.ShouldBe(afterWinner.Count);
        afterStale.ShouldAllBe(row => row.SameAs(afterWinner.Single(w => w.Id == row.Id)), "a refused swap changes no row");
        var stored = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        stored.Hash.ShouldBe(winner.Hash);
        stored.Salt.ShouldBe(winner.Salt);

        (await ReplaceAsync(user.Id, winner.Hash, loser)).ShouldBeTrue("the expected hash is the stored one");
        var replaced = await UpgradeFixture.CredentialOfAsync(factory, user.Id);
        replaced.Hash.ShouldBe(loser.Hash);
        replaced.Salt.ShouldBe(loser.Salt);
    }

    private Task<bool> ReplaceAsync(Guid userId, byte[] expectedHash, PasswordCredential replacement) =>
        factory.QueryDatabaseAsync(context =>
            new CompanyScorecard.Persistence.Repositories.UserRepository(context).TryReplaceCredentialAsync(userId, expectedHash, replacement, Ct));

    [Fact]
    public void CB5_HostBuildsThePasswordHasherAtStartup_BeforeAnyRequestOrResolve()
    {
        // The hasher registration is wrapped to record when the container first builds it.
        CompanyScorecard.WebAPI.Security.IdentityPasswordCredentialHasher? built = null;
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IPasswordCredentialHasher>();
            services.AddSingleton<IPasswordCredentialHasher>(_ => built = new CompanyScorecard.WebAPI.Security.IdentityPasswordCredentialHasher());
        }));

        _ = host.Services; // starts the host; the test resolves nothing and sends no request

        built.ShouldNotBeNull("Program builds the singleton right after Build(), not on the first sign-in");
        built.CreateCount.ShouldBe(1, "the dummy was made with it");
    }

    [Fact]
    public async Task CB7_ModelHasNoPendingChanges()
    {
        var pending = await factory.QueryDatabaseAsync(context => Task.FromResult(context.Database.HasPendingModelChanges()));

        pending.ShouldBeFalse("spec 0013 needs no schema change");
    }

    private static void AssertCurrentFormat(PasswordCredential credential)
    {
        credential.Salt.ShouldBeEmpty();
        var info = PasswordCredentialFormat.Describe(credential);
        info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3);
        info.Prf.ShouldBe(PasswordHashing.HmacSha512PrfId);
        info.IterationCount.ShouldBe(PasswordHashing.CurrentIterationCount);
    }

    private Task<HttpResponseMessage> SignInAsync(string email, string password) => SignInAsync(factory, email, password);

    private static Task<HttpResponseMessage> SignInAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host, string email, string password) =>
        host.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);
}

/// <summary>Database helpers of the credential tests (spec 0013).</summary>
public static class UpgradeFixture
{
    public sealed record UserRow(Guid Id, string Email, string FullName, Role Role, Guid OrganizationId, byte[] Hash, byte[] Salt)
    {
        public bool SameAs(UserRow other) =>
            Id == other.Id && Email == other.Email && FullName == other.FullName && Role == other.Role
            && OrganizationId == other.OrganizationId && Hash.AsSpan().SequenceEqual(other.Hash) && Salt.AsSpan().SequenceEqual(other.Salt);
    }

    public static async Task<(Guid Id, string Email)> AddUserAsync(ScorecardApiFactory factory, TestOrganization organization, Role role, PasswordCredential credential)
    {
        var email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid().ToString("N")[..8]}@upgrade.test";
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organization.Id,
            Email = email,
            FullName = $"{role} upgrade",
            Role = role,
            PasswordHash = credential.Hash,
            PasswordSalt = credential.Salt,
        };
        await factory.QueryDatabaseAsync(async context =>
        {
            context.Users.Add(user);
            await context.SaveChangesAsync(Ct);
            return 0;
        });
        return (user.Id, email);
    }

    public static Task<PasswordCredential> CredentialOfAsync(ScorecardApiFactory factory, Guid userId) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var user = await context.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Id == userId, Ct);
            return new PasswordCredential(user.PasswordHash, user.PasswordSalt);
        });

    public static Task<List<UserRow>> AllUsersAsync(ScorecardApiFactory factory) =>
        factory.QueryDatabaseAsync(context =>
            context.Users.IgnoreQueryFilters().AsNoTracking().OrderBy(u => u.Id)
                .Select(u => new UserRow(u.Id, u.Email, u.FullName, u.Role, u.OrganizationId, u.PasswordHash, u.PasswordSalt))
                .ToListAsync(Ct));

    /// <summary>
    /// Test only: a trigger that refuses every UPDATE of one user's row, so the credential upgrade cannot be saved (CB-4).
    /// Disposing drops the trigger and its function.
    /// </summary>
    public static async Task<IAsyncDisposable> RefuseCredentialUpdatesAsync(ScorecardApiFactory factory, Guid userId)
    {
        var name = "refuse_update_" + Guid.NewGuid().ToString("N")[..12];
        await ExecuteAsync(factory, $"""
            CREATE FUNCTION {name}() RETURNS trigger AS $$
            BEGIN
              IF OLD.id = '{userId}' THEN RAISE EXCEPTION 'test-only: this user cannot be updated'; END IF;
              RETURN NEW;
            END $$ LANGUAGE plpgsql;
            CREATE TRIGGER {name} BEFORE UPDATE ON users FOR EACH ROW EXECUTE FUNCTION {name}();
            """);
        return new Dropper(factory, name);
    }

    private static async Task ExecuteAsync(ScorecardApiFactory factory, string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private sealed class Dropper(ScorecardApiFactory factory, string name) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() =>
            await ExecuteAsync(factory, $"DROP TRIGGER {name} ON users; DROP FUNCTION {name}();");
    }
}
