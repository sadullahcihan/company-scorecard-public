using System.Net;
using System.Text.Json;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-6 at the API: every changed field writes one event (old, new, actor, time) in the save's transaction; nothing else writes one.</summary>
[Trait("Category", "Integration")]
public class OrganizationSettingsEventLogTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 8, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC6_NameChange_OneEvent_WithOldNewActorTime()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("events-name");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();

        (await owner.PutSettingsAsync("Yeni Kurum Adı", 1, seen.VersionOfSettings())).StatusCode.ShouldBe(HttpStatusCode.OK);

        var entry = (await factory.OrganizationEventsAsync(organization)).ShouldHaveSingleItem();
        entry.Event.ShouldBe("NameChanged");
        entry.EntityType.ShouldBe("Organization");
        entry.EntityId.ShouldBe(organization.Id);
        entry.ActorUserId.ShouldBe(organization.OwnerId);
        entry.CreatedAt.ShouldBe(factory.Clock.GetUtcNow());
        entry.Detail.ShouldBeNull();
        using var payload = JsonDocument.Parse(entry.Payload!);
        payload.RootElement.GetProperty("old").GetString().ShouldBe(organization.Name);
        payload.RootElement.GetProperty("new").GetString().ShouldBe("Yeni Kurum Adı");
        entry.Payload!.ShouldNotContain(organization.OwnerEmail); // never an e-mail
    }

    [Fact]
    public async Task AC6_BothChanged_TwoEvents()
    {
        var organization = await factory.CreateOrganizationAsync("events-both");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();

        (await owner.PutSettingsAsync("İki Alan", 4, seen.VersionOfSettings())).StatusCode.ShouldBe(HttpStatusCode.OK);

        var entries = await factory.OrganizationEventsAsync(organization);
        entries.Select(e => e.Event).Order().ShouldBe(["FiscalYearStartChanged", "NameChanged"]);
        var month = entries.Single(e => e.Event == "FiscalYearStartChanged");
        using var payload = JsonDocument.Parse(month.Payload!);
        payload.RootElement.GetProperty("old").GetInt32().ShouldBe(1);
        payload.RootElement.GetProperty("new").GetInt32().ShouldBe(4);
        entries.ShouldAllBe(e => e.ActorUserId == organization.OwnerId);
    }

    [Fact]
    public async Task AC6_NoChange_NoEvent_VersionUnchanged()
    {
        var organization = await factory.CreateOrganizationAsync("events-nochange");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();

        var response = await owner.PutSettingsAsync("  " + organization.Name + "  ", 1, seen.VersionOfSettings()); // same after the trim

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).VersionOfSettings().ShouldBe(seen.VersionOfSettings());
        (await owner.GetSettingsAsync()).VersionOfSettings().ShouldBe(seen.VersionOfSettings());
        (await factory.OrganizationEventsAsync(organization)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC6_400_409_Failed_WriteNoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("events-fail");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = (await owner.GetSettingsAsync()).VersionOfSettings();

        // 400: validation runs before the handler.
        (await owner.PutSettingsAsync("", 3, seen)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // 409: a stale version.
        (await owner.PutSettingsAsync("Bir", 3, seen)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var afterFirst = (await factory.OrganizationEventsAsync(organization)).Count;
        (await owner.PutSettingsAsync("İki", 5, seen)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await factory.OrganizationEventsAsync(organization)).Count.ShouldBe(afterFirst);

        // A failing event write rolls the change back with it: nothing is saved, no event remains.
        var current = await owner.GetSettingsAsync();
        var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEventLogRepository>();
            services.AddScoped<IEventLogRepository, ThrowingEventLogRepository>();
        }));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));

        var response = await client.PutSettingsAsync("Hiç Yazılmaz", 8, current.VersionOfSettings());

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var stored = await owner.GetSettingsAsync();
        stored.GetProperty("name").GetString().ShouldBe("Bir");
        stored.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(3);
        stored.VersionOfSettings().ShouldBe(current.VersionOfSettings());
        (await factory.OrganizationEventsAsync(organization)).Count.ShouldBe(afterFirst);
    }

    [Fact]
    public async Task AC6_EventInsertFailingAtSaveTime_RollsTheChangeBack_NoEvent()
    {
        var organization = await factory.CreateOrganizationAsync("events-savefail");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var current = await owner.GetSettingsAsync();
        var originalName = current.GetProperty("name").GetString();
        var originalMonth = current.GetProperty("fiscalYearStartMonth").GetInt32();
        var eventsBefore = (await factory.OrganizationEventsAsync(organization)).Count;

        // The repository is the real one: the event is added fine and the failure comes only when the save runs.
        var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<ScorecardDbContext>(options => options.AddInterceptors(new FailOnEventLogSaveInterceptor()))));
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(organization.OwnerEmail, factory.OwnerPassword));

        var response = await client.PutSettingsAsync("Kaydedilemeyen Ad", 9, current.VersionOfSettings());

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var stored = await owner.GetSettingsAsync();
        stored.GetProperty("name").GetString().ShouldBe(originalName);
        stored.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(originalMonth);
        stored.VersionOfSettings().ShouldBe(current.VersionOfSettings());
        (await factory.OrganizationEventsAsync(organization)).Count.ShouldBe(eventsBefore);
    }

    [Fact]
    public async Task AC6_EventLog_RefusesUpdateDelete()
    {
        var organization = await factory.CreateOrganizationAsync("events-append");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();
        (await owner.PutSettingsAsync("Değişmez Kayıt", 2, seen.VersionOfSettings())).StatusCode.ShouldBe(HttpStatusCode.OK);
        var before = await factory.OrganizationEventsAsync(organization);
        before.Count.ShouldBe(2);

        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        foreach (var sql in new[]
        {
            $"UPDATE event_logs SET payload = '{{}}' WHERE entity_id = '{organization.Id}'",
            $"UPDATE event_logs SET event = 'Tampered' WHERE entity_id = '{organization.Id}'",
            $"DELETE FROM event_logs WHERE entity_id = '{organization.Id}'",
        })
        {
            await using var command = new NpgsqlCommand(sql, connection);
            var error = await Should.ThrowAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync(Ct));
            error.MessageText.ShouldContain("append-only");
        }

        (await factory.OrganizationEventsAsync(organization)).Select(e => e.Payload).ShouldBe(before.Select(e => e.Payload));
    }

    /// <summary>An event log that cannot be written, to prove the profile change and its event are one transaction.</summary>
    private sealed class ThrowingEventLogRepository : IEventLogRepository
    {
        public Task AddAsync(EventLog entry, CancellationToken cancellationToken) => throw new InvalidOperationException("event log unavailable");

        public Task<IReadOnlyList<EventView>> GetLatestAsync(string entityType, Guid entityId, int count, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("event log unavailable");
    }

    /// <summary>Throws while the unit of work saves an EventLog row, so the organization change is already tracked when it fails.</summary>
    private sealed class FailOnEventLogSaveInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            FailIfEventLogIsBeingSaved(eventData.Context);
            return result;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            FailIfEventLogIsBeingSaved(eventData.Context);
            return ValueTask.FromResult(result);
        }

        private static void FailIfEventLogIsBeingSaved(DbContext? context)
        {
            if (context is not null && context.ChangeTracker.Entries<EventLog>().Any(entry => entry.State == EntityState.Added))
            {
                throw new InvalidOperationException("event log insert failed at save time");
            }
        }
    }
}
