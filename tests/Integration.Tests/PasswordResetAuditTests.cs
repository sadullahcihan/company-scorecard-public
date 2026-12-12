using System.Net;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0019, requirement 10 and AC-8: one append-only event per successful reset, in its transaction, without any secret.</summary>
[Trait("Category", "Integration")]
public class PasswordResetAuditTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string Temporary = "denetim-gecici-12";

    [Fact]
    public async Task AC8_Reset_WritesExactlyOneEvent_NoSecret()
    {
        var organization = await factory.CreateOrganizationAsync("reset-audit");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "audit");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = await factory.CredentialStateAsync(mert.Id);

        (await owner.ResetPasswordAsync(mert.Id, before.AccessVersion, Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var entry = (await factory.UserEventsAsync(mert.Id)).ShouldHaveSingleItem();
        entry.Event.ShouldBe("PasswordReset");
        entry.EntityType.ShouldBe("User");
        (entry.ActorUserId, entry.EntityId, entry.OrganizationId).ShouldBe((organization.OwnerId, mert.Id, organization.Id));
        entry.CreatedAt.ShouldBe(factory.Clock.GetUtcNow());
        entry.Payload.ShouldBeNull();
        entry.Detail.ShouldBeNull();
        var after = await factory.CredentialStateAsync(mert.Id);
        var text = string.Join('\n', (await factory.UserEventsOfAsync(organization)).Select(e => $"{e.EntityType}|{e.Event}|{e.Detail}|{e.Payload}"));
        text.ShouldNotContain("@");
        text.ShouldNotContain(Temporary, Case.Insensitive);
        text.ShouldNotContain(factory.OwnerPassword, Case.Insensitive);
        foreach (var secret in new[] { before.Hash, after.Hash, after.Salt }.Where(secret => secret.Length > 0))
        {
            text.ShouldNotContain(Convert.ToHexString(secret), Case.Insensitive);
            text.ShouldNotContain(Convert.ToBase64String(secret));
        }
    }

    [Fact]
    public async Task AC8_RefusedConflictUnauthorizedFailed_WriteNone()
    {
        var organization = await factory.CreateOrganizationAsync("reset-audit-none");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "none");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var version = await owner.UserVersionAsync(mert.Id);

        (await owner.ResetPasswordAsync(mert.Id, version, "kisa")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.ResetPasswordAsync(mert.Id, version + 2, Temporary)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await sales.ResetPasswordAsync(mert.Id, version, Temporary)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.CreateClient().ResetPasswordAsync(mert.Id, version, Temporary)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await owner.ResetPasswordAsync(organization.OwnerId, await owner.UserVersionAsync(organization.OwnerId), Temporary)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await factory.UserEventsOfAsync(organization)).Where(e => e.Event == "PasswordReset").ShouldBeEmpty();
    }

    [Fact]
    public async Task AC8_ForcedFailureAfterWrite_RollsBackBoth()
    {
        var organization = await factory.CreateOrganizationAsync("reset-audit-fail");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "fail");
        factory.FreshClock();
        var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<ScorecardDbContext>(options => options.AddInterceptors(new FailOnEventLogSaveInterceptor()))));
        var owner = failing.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new("Bearer", await owner.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));
        await factory.LockAsync(mert.Email);
        var before = await factory.CredentialStateAsync(mert.Id);

        var response = await owner.ResetPasswordAsync(mert.Id, before.AccessVersion, Temporary);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var after = await factory.CredentialStateAsync(mert.Id);
        after.Fingerprint().ShouldBe(before.Fingerprint());
        (await factory.UserEventsAsync(mert.Id)).ShouldBeEmpty();
        (await factory.CreateClient().SignInAsync(mert.Email, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests, "a rolled-back reset leaves the lock");
    }

    [Fact]
    public async Task AC8_EventLogStillAppendOnly()
    {
        var organization = await factory.CreateOrganizationAsync("reset-audit-append");
        var mert = await factory.AddUserAsync(organization, Role.Sales, "append");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        (await owner.ResetPasswordAsync(mert.Id, await owner.UserVersionAsync(mert.Id), Temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        foreach (var sql in new[]
        {
            $"UPDATE event_logs SET event = 'Tampered' WHERE entity_id = '{mert.Id}'",
            $"DELETE FROM event_logs WHERE entity_id = '{mert.Id}'",
        })
        {
            await using var command = new NpgsqlCommand(sql, connection);
            (await Should.ThrowAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync(Ct))).MessageText.ShouldContain("append-only");
        }

        (await factory.UserEventsAsync(mert.Id)).Select(e => e.Event).ShouldBe(["PasswordReset"]);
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
