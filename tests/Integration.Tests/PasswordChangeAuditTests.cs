using System.Net;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0017, requirement 15 and AC-13: one append-only event per successful change, in its transaction; a lock is a log line.</summary>
[Trait("Category", "Integration")]
public class PasswordChangeAuditTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string NewPassword = "denetim için yeni şifre";

    [Fact]
    public async Task AC13_Change_WritesExactlyOneEvent_NoSecret()
    {
        var organization = await factory.CreateOrganizationAsync("audit-change");
        var user = await factory.AddUserAsync(organization, Role.Finance, "audit");
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
        var before = await factory.CredentialStateAsync(user.Id);

        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword));

        var entry = (await factory.UserEventsAsync(user.Id)).ShouldHaveSingleItem();
        entry.Event.ShouldBe("PasswordChanged");
        entry.EntityType.ShouldBe("User");
        (entry.ActorUserId, entry.EntityId, entry.OrganizationId).ShouldBe((user.Id, user.Id, organization.Id));
        entry.CreatedAt.ShouldBe(factory.Clock.GetUtcNow());
        var after = await factory.CredentialStateAsync(user.Id);
        var text = string.Join('\n', (await factory.UserEventsOfAsync(organization)).Select(e => $"{e.EntityType}|{e.Event}|{e.Detail}|{e.Payload}"));
        text.ShouldNotContain("@");
        text.ShouldNotContain(user.Email, Case.Insensitive);
        text.ShouldNotContain(NewPassword, Case.Insensitive);
        text.ShouldNotContain(factory.OwnerPassword, Case.Insensitive);
        foreach (var secret in new[] { before.Hash, after.Hash, after.Hash[13..29], after.Hash[29..] })
        {
            text.ShouldNotContain(Convert.ToHexString(secret), Case.Insensitive);
            text.ShouldNotContain(Convert.ToBase64String(secret));
        }
    }

    [Fact]
    public async Task AC13_ForcedChange_InitialPasswordSet()
    {
        var organization = await factory.CreateOrganizationAsync("audit-forced");
        var elif = await factory.AddThroughOwnerAsync(organization, "Sales", "audit");
        var client = await factory.SignedInClientAsync(elif.Email, UserAdminApi.NewUserPassword);

        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(UserAdminApi.NewUserPassword, NewPassword));

        var events = await factory.UserEventsAsync(elif.Id);
        events.Select(e => e.Event).ShouldBe(["Added", "InitialPasswordSet"]);
        events[1].ActorUserId.ShouldBe(elif.Id);
        events[1].Payload.ShouldBeNull();
    }

    [Fact]
    public async Task AC13_RefusedWrongLockedUnauthorized_WriteNone()
    {
        var organization = await factory.CreateOrganizationAsync("audit-none");
        var user = await factory.AddUserAsync(organization, Role.Viewer, "none");
        factory.FreshClock();
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);

        (await client.ChangePasswordAsync(factory.OwnerPassword, "kisa")).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // refused
        (await client.ChangePasswordAsync("yanlis-mevcut-sifre", NewPassword)).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // wrong
        await (await factory.CreateClient().ChangePasswordAsync(factory.OwnerPassword, NewPassword)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized); // unauthorized
        for (var i = 0; i < 4; i++)
        {
            await factory.CreateClient().SignInAsync(user.Email, "yanlis-sifre-123");
        }

        await PasswordChangeTests.ShouldBeChangeLockAsync(await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword)); // locked

        (await factory.UserEventsOfAsync(organization)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC13_ForcedFailureAfterWrite_RollsBackBoth()
    {
        var organization = await factory.CreateOrganizationAsync("audit-fail");
        var elif = await factory.AddThroughOwnerAsync(organization, "Finance", "fail");
        var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<ScorecardDbContext>(options => options.AddInterceptors(new FailOnEventLogSaveInterceptor()))));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(elif.Email, UserAdminApi.NewUserPassword));
        var before = await factory.CredentialStateAsync(elif.Id);

        var response = await client.ChangePasswordAsync(UserAdminApi.NewUserPassword, NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var after = await factory.CredentialStateAsync(elif.Id);
        after.Hash.ShouldBe(before.Hash);
        after.Salt.ShouldBe(before.Salt);
        (after.AccessVersion, after.Required).ShouldBe((before.AccessVersion, true));
        (await factory.UserEventsAsync(elif.Id)).Select(e => e.Event).ShouldBe(["Added"]);
    }

    // Review R-2: the current password was right; the save failing afterwards is not a failed attempt.
    [Fact]
    public async Task R2_RightCurrent_SaveFails_AttemptNotCounted()
    {
        var organization = await factory.CreateOrganizationAsync("audit-release");
        var user = await factory.AddUserAsync(organization, Role.Finance, "release");
        factory.FreshClock();
        var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<ScorecardDbContext>(options => options.AddInterceptors(new FailOnEventLogSaveInterceptor()))));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(user.Email, factory.OwnerPassword));
        for (var i = 0; i < 2; i++)
        {
            await (await factory.CreateClient().SignInAsync(user.Email, "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        (await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        (await factory.FailuresOfAsync(user.Email)).Count.ShouldBe(2, "the two wrong sign-ins stay counted, the right current password does not");
    }

    [Fact]
    public async Task AC13_EventLogStillAppendOnly()
    {
        var organization = await factory.CreateOrganizationAsync("audit-append");
        var user = await factory.AddUserAsync(organization, Role.Sales, "append");
        var client = await factory.SignedInClientAsync(user.Email, factory.OwnerPassword);
        await client.UseReplacementTokenAsync(await client.ChangePasswordAsync(factory.OwnerPassword, NewPassword));

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        foreach (var sql in new[]
        {
            $"UPDATE event_logs SET event = 'Tampered' WHERE entity_id = '{user.Id}'",
            $"DELETE FROM event_logs WHERE entity_id = '{user.Id}'",
        })
        {
            await using var command = new NpgsqlCommand(sql, connection);
            (await Should.ThrowAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync(Ct))).MessageText.ShouldContain("append-only");
        }

        (await factory.UserEventsAsync(user.Id)).Select(e => e.Event).ShouldBe(["PasswordChanged"]);
    }

    [Fact]
    public async Task AC13_LockWarningLine_NoEmail()
    {
        var organization = await factory.CreateOrganizationAsync("audit-lock");
        var user = await factory.AddUserAsync(organization, Role.Sales, "lockline");
        var unknown = $"kimse-{Guid.NewGuid():N}@boreas.example";
        var logs = new CapturingLoggerProvider();
        var host = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        factory.FreshClock();

        foreach (var email in new[] { user.Email, unknown })
        {
            for (var i = 0; i < 6; i++)
            {
                await host.CreateClient().SignInAsync(email, "yanlis-sifre-123");
            }
        }

        var lines = logs.Entries.Where(e => e.Message.StartsWith("Sign-in locked", StringComparison.Ordinal)).ToList();
        lines.Count.ShouldBe(2, "one warning line per lock, not per locked attempt");
        lines.ShouldAllBe(e => e.Level == LogLevel.Warning);
        lines[0].Message.ShouldContain(user.Id.ToString());
        lines[1].Message.ShouldEndWith("user none");
        logs.Entries.ShouldAllBe(e => !e.ToString().Contains(user.Email, StringComparison.OrdinalIgnoreCase) && !e.ToString().Contains(unknown, StringComparison.OrdinalIgnoreCase));
        (await factory.UserEventsOfAsync(organization)).ShouldBeEmpty("locks are not events");
    }

    /// <summary>Fails the save as soon as it holds an event log row, after the credential change itself was staged.</summary>
    private sealed class FailOnEventLogSaveInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<EventLog>().Any(e => e.State == EntityState.Added))
            {
                throw new InvalidOperationException("save failed");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
