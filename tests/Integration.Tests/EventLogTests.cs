using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-9: every status change and revision writes one event log entry; the log is append-only, also in the database.</summary>
[Trait("Category", "Integration")]
public class EventLogTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC9_EachStatusChangeAndRevision_WritesOneEvent()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var salesUserId = await factory.UserIdAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        // Won after two revisions.
        var created = await sales.CreateQuoteAsync(factory, customerId, "Olay kaydı 1", 1000m);
        var id = created.GetProperty("id").GetGuid();
        var number = created.GetProperty("number").GetString()!;
        (await factory.EventsOfAsync(id)).Select(e => e.Event).ShouldBe(["Created"]);

        // Editing a draft is neither a status change nor a revision: no entry.
        var edit = await sales.PutAsJsonAsync(
            $"/api/quotes/{id}",
            new { customerId, title = "Olay kaydı 1 (düzenli)", amount = 1000m, validUntil = factory.LocalDatePlus(30), version = created.GetProperty("version").GetUInt32() },
            Ct);
        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.EventsOfAsync(id)).Count.ShouldBe(1);

        var sent = await (await sales.SendQuoteAsync(await edit.ReadJsonAsync())).ReadJsonAsync();
        var r1 = await (await sales.PostRevisionAsync(factory, sent, 1100m, "bir")).ReadJsonAsync();
        var r2 = await (await sales.PostRevisionAsync(factory, r1, 1200m, "iki")).ReadJsonAsync();

        // A refused attempt writes nothing.
        await (await sales.PostRevisionAsync(factory, r2, 1300m, "")).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        await (await sales.CloseQuoteAsync(r2, "LOST")).ShouldBeProblemAsync(HttpStatusCode.BadRequest);

        await sales.CloseQuoteAsync(r2, "WON");

        var events = await factory.EventsOfAsync(id);
        events.Select(e => e.Event).ShouldBe(["Created", "Sent", "Revised", "Revised", "Won"]);
        events.Select(e => e.Detail).ShouldBe([number, number, $"{number} R1", $"{number} R2", number]);
        events.ShouldAllBe(e => e.EntityType == "Quote" && e.EntityId == id && e.ActorUserId == salesUserId);
        events.ShouldAllBe(e => e.CreatedAt == factory.Clock.GetUtcNow());

        // Lost carries its reason; abandoned from a draft also logs once.
        var toLose = await sales.SentQuoteAsync(factory, customerId, "Olay kaydı 2");
        await sales.CloseQuoteAsync(toLose, "LOST", "COMPETITOR", "rakip");
        var lostEvents = await factory.EventsOfAsync(toLose.GetProperty("id").GetGuid());
        lostEvents.Select(e => e.Event).ShouldBe(["Created", "Sent", "Lost"]);
        lostEvents[^1].Detail.ShouldBe($"{toLose.GetProperty("number").GetString()} COMPETITOR");

        var toDrop = await sales.CreateQuoteAsync(factory, customerId, "Olay kaydı 3");
        await sales.CloseQuoteAsync(toDrop, "ABANDONED");
        (await factory.EventsOfAsync(toDrop.GetProperty("id").GetGuid())).Select(e => e.Event).ShouldBe(["Created", "Abandoned"]);
    }

    [Fact]
    public async Task AC9_Database_RefusesUpdateDeleteTruncate()
    {
        // Real rows exist: a sent quote has R0 and a Sent event.
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var quote = await sales.SentQuoteAsync(factory, customerId, "Silinemez", 1234m);
        await sales.PostRevisionAsync(factory, quote, 1500m, "revizyon");
        var id = quote.GetProperty("id").GetGuid();
        var revisionsBefore = await factory.RevisionsOfAsync(id);
        var eventsBefore = await factory.EventsOfAsync(id);
        revisionsBefore.Count.ShouldBeGreaterThan(1);

        // The raw database login — bypassing the application and its DbContext guard.
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);

        string[] statements =
        [
            "UPDATE quote_revisions SET amount = 1",
            "UPDATE quote_revisions SET change_note = 'tampered'",
            "DELETE FROM quote_revisions",
            "TRUNCATE quote_revisions",
            "UPDATE event_logs SET event = 'Tampered'",
            "UPDATE event_logs SET detail = 'tampered'",
            "DELETE FROM event_logs",
            "TRUNCATE event_logs",
            "TRUNCATE event_logs, quote_revisions",
        ];
        foreach (var statement in statements)
        {
            await using var command = new NpgsqlCommand(statement, connection);
            var exception = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Ct), statement);
            exception.MessageText.ShouldContain("append-only", Case.Insensitive, statement);
        }

        // Nothing changed.
        (await factory.RevisionsOfAsync(id)).Select(r => (r.Number, r.Amount, r.ChangeNote)).ShouldBe(revisionsBefore.Select(r => (r.Number, r.Amount, r.ChangeNote)));
        (await factory.EventsOfAsync(id)).Select(e => (e.Event, e.Detail)).ShouldBe(eventsBefore.Select(e => (e.Event, e.Detail)));
    }
}
