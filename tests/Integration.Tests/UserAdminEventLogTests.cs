using System.Net;
using System.Text.Json;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0012 AC-10: every successful user change writes one event in its transaction, with no e-mail and no credential; nothing else writes one.</summary>
[Trait("Category", "Integration")]
public class UserAdminEventLogTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC10_Add_OneEvent_NameAndRole()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("event-add");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var id = await (await owner.AddUserAsync("Mert Kaya", "mert.event@yeni.example", "Finance")).ChangedUserIdAsync();

        var entry = (await factory.UserEventsAsync(id)).ShouldHaveSingleItem();
        entry.Event.ShouldBe("Added");
        entry.EntityType.ShouldBe("User");
        entry.ActorUserId.ShouldBe(organization.OwnerId);
        entry.OrganizationId.ShouldBe(organization.Id);
        entry.CreatedAt.ShouldBe(factory.Clock.GetUtcNow());
        using var payload = JsonDocument.Parse(entry.Payload!);
        payload.RootElement.GetProperty("name").GetString().ShouldBe("Mert Kaya");
        payload.RootElement.GetProperty("role").GetString().ShouldBe("Finance");
    }

    [Fact]
    public async Task AC10_RoleChange_OneEvent_OldNew()
    {
        var organization = await factory.CreateOrganizationAsync("event-role");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.SalesEmail);

        (await owner.ChangeRoleAsync(id, "Viewer", await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var entry = (await factory.UserEventsAsync(id)).ShouldHaveSingleItem();
        entry.Event.ShouldBe("RoleChanged");
        entry.ActorUserId.ShouldBe(organization.OwnerId);
        using var payload = JsonDocument.Parse(entry.Payload!);
        payload.RootElement.GetProperty("old").GetString().ShouldBe("Sales");
        payload.RootElement.GetProperty("new").GetString().ShouldBe("Viewer");
    }

    [Fact]
    public async Task AC10_Deactivate_Reactivate_OneEventEach()
    {
        var organization = await factory.CreateOrganizationAsync("event-status");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.FinanceEmail);

        (await owner.DeactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.ReactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await factory.UserEventsAsync(id)).Select(e => e.Event).ShouldBe(["Deactivated", "Reactivated"]);
    }

    [Fact]
    public async Task AC10_SelfChange_ActorIsSubject()
    {
        var organization = await factory.CreateOrganizationAsync("event-self");
        var secondEmail = await factory.AddNamedUserAsync(organization, Role.Owner, "İkinci Sahip");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.ChangeRoleAsync(organization.OwnerId, "Finance", await owner.UserVersionAsync(organization.OwnerId))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var entry = (await factory.UserEventsAsync(organization.OwnerId)).ShouldHaveSingleItem();
        entry.ActorUserId.ShouldBe(organization.OwnerId);
        entry.EntityId.ShouldBe(organization.OwnerId);
        secondEmail.ShouldNotBeNull();
    }

    [Fact]
    public async Task AC10_NoSecretInStoredEvents()
    {
        var organization = await factory.CreateOrganizationAsync("event-secret");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var email = $"gizli.{Guid.NewGuid():N}@yeni.example";
        var id = await (await owner.AddUserAsync("Gizli Kişi", email, "Sales", "cok-gizli-sifre-9")).ChangedUserIdAsync();
        (await owner.ChangeRoleAsync(id, "Viewer", await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.DeactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.ReactivateAsync(id, await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var user = await factory.UserRowAsync(id);

        var events = await factory.UserEventsOfAsync(organization);

        events.Count.ShouldBe(4);
        var text = string.Join('\n', events.Select(e => $"{e.EntityType}|{e.Event}|{e.Detail}|{e.Payload}"));
        text.ShouldNotContain(email, Case.Insensitive);
        text.ShouldNotContain("@");
        text.ShouldNotContain("cok-gizli", Case.Insensitive);
        foreach (var secret in new[] { user.PasswordHash, user.PasswordSalt }.Where(bytes => bytes.Length > 0))
        {
            text.ShouldNotContain(Convert.ToHexString(secret), Case.Insensitive);
            text.ShouldNotContain(Convert.ToBase64String(secret));
        }
    }

    [Fact]
    public async Task AC10_400_409_403_401_NoOp_Failed_NoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("event-none");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var viewerId = await factory.UserIdAsync(organization.ViewerEmail);
        var version = await owner.UserVersionAsync(viewerId);

        (await owner.AddUserAsync("", "x@y.example", "Sales")).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // 400
        (await owner.ChangeRoleAsync(organization.OwnerId, "Viewer", await owner.UserVersionAsync(organization.OwnerId))).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // last Owner
        (await owner.ChangeRoleAsync(viewerId, "Sales", version + 5)).StatusCode.ShouldBe(HttpStatusCode.Conflict); // 409
        (await sales.ChangeRoleAsync(viewerId, "Sales", version)).StatusCode.ShouldBe(HttpStatusCode.Forbidden); // 403
        (await factory.CreateClient().ChangeRoleAsync(viewerId, "Sales", version)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // 401
        (await owner.ChangeRoleAsync(viewerId, "Viewer", version)).StatusCode.ShouldBe(HttpStatusCode.OK); // no-op
        (await owner.ReactivateAsync(salesId, await owner.UserVersionAsync(salesId))).StatusCode.ShouldBe(HttpStatusCode.OK); // no-op

        (await factory.UserEventsOfAsync(organization)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC10_FailureAtSaveTime_RollsTheChangeBack_NoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("event-savefail");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.SalesEmail);
        var version = await owner.UserVersionAsync(id);

        // The event is added fine; the failure comes only when the save runs, so the change and the event must both be gone.
        var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<ScorecardDbContext>(options => options.AddInterceptors(new FailOnEventLogSaveInterceptor()))));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));

        var response = await client.ChangeRoleAsync(id, "Viewer", version);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var row = await factory.UserRowAsync(id);
        (row.Role, row.AccessVersion).ShouldBe((Role.Sales, version));
        (await factory.UserEventsOfAsync(organization)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC10_EventLog_RefusesUpdateDelete()
    {
        var organization = await factory.CreateOrganizationAsync("event-append");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = await factory.UserIdAsync(organization.SalesEmail);
        (await owner.ChangeRoleAsync(id, "Viewer", await owner.UserVersionAsync(id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        var before = await factory.UserEventsAsync(id);
        before.Count.ShouldBe(1);

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        foreach (var sql in new[]
        {
            $"UPDATE event_logs SET payload = '{{}}' WHERE entity_id = '{id}'",
            $"UPDATE event_logs SET event = 'Tampered' WHERE entity_id = '{id}'",
            $"DELETE FROM event_logs WHERE entity_id = '{id}'",
        })
        {
            await using var command = new NpgsqlCommand(sql, connection);
            var error = await Should.ThrowAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync(Ct));
            error.MessageText.ShouldContain("append-only");
        }

        (await factory.UserEventsAsync(id)).Select(e => e.Payload).ShouldBe(before.Select(e => e.Payload));
    }

    /// <summary>Fails the save as soon as it holds an event log row, after the change itself was staged.</summary>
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
