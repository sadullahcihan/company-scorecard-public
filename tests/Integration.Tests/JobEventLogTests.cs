using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-14: every job change writes one event, the log offers no change, the detail shows the latest entries.</summary>
[Trait("Category", "Integration")]
public class JobEventLogTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC14_EachWrite_WritesOneEvent()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("each-write");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var quote = await owner.SentQuoteAsync(factory, organization.CustomerId, "Olaylı iş", 100000m);

        var won = await (await owner.CloseQuoteAsync(quote, "WON")).ReadJsonAsync();

        var jobId = won.GetProperty("job").GetProperty("id").GetGuid();
        var created = await JobEventsAsync(jobId);
        var entry = created.ShouldHaveSingleItem();
        entry.Event.ShouldBe("JobCreated");
        entry.ActorUserId.ShouldBe(organization.OwnerId);
        entry.EntityType.ShouldBe("Job");
        entry.Detail.ShouldBe($"job=IS-001; quote={quote.GetProperty("number").GetString()}; amount=100000.00");

        // Saving the plan writes exactly one more; a refused save writes none.
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        (await owner.SavePlanAsync(jobId, [JobPlanClient.Item("Eksik", 1m)])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JobEventsAsync(jobId)).Count.ShouldBe(1);
        var saved = await owner.SavePlanAsync(jobId, [JobPlanClient.Item("Peşinat", 100000m)]);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync(Ct));
        var events = await JobEventsAsync(jobId);
        events.Select(e => e.Event).ShouldBe(["JobCreated", "PlanSaved"]);
        events[1].Detail.ShouldBe("job=IS-001; items=1; amount=100000.00");
        events[1].ActorUserId.ShouldBe(organization.OwnerId);

        // Every money write writes exactly one more, with the item or invoice number and the amount; a refused one writes none.
        var itemId = (await owner.GetJobAsync(jobId)).ItemNamed("Peşinat").GetProperty("id").GetGuid();
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var financeId = await factory.UserIdAsync(organization.FinanceEmail);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        (await finance.InvoiceAsync(jobId, itemId, "FT-12", "2026-12-06", 1m)).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // not the item's amount
        (await JobEventsAsync(jobId)).Count.ShouldBe(2);
        var invoiceId = (await finance.InvoiceAsync(jobId, itemId, "FT-12", "2026-12-06", 100000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Peşinat").GetProperty("id").GetGuid();
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var collectionId = (await finance.CollectAsync(jobId, invoiceId, "2026-12-07", 25000.5m, "Havale").ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Peşinat").GetProperty("collections")[0].GetProperty("id").GetGuid();
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await finance.ChangeTermAsync(jobId, 45).ExpectAsync(HttpStatusCode.OK);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await finance.CancelCollectionAsync(jobId, collectionId, "Yanlış tutar").ExpectAsync(HttpStatusCode.OK);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await finance.CancelInvoiceAsync(jobId, invoiceId, "Hatalı fatura").ExpectAsync(HttpStatusCode.OK);

        var all = await JobEventsAsync(jobId);
        all.Select(e => e.Event).ShouldBe(["JobCreated", "PlanSaved", "InvoiceRecorded", "CollectionRecorded", "PaymentTermChanged", "CollectionCancelled", "InvoiceCancelled"]);
        all[2].Detail.ShouldBe("job=IS-001; item=Peşinat; invoice=FT-12; amount=100000.00");
        all[3].Detail.ShouldBe("job=IS-001; item=Peşinat; invoice=FT-12; amount=25000.50; date=2026-12-07");
        all[4].Detail.ShouldBe("job=IS-001; days=45");
        all[5].Detail.ShouldBe("job=IS-001; item=Peşinat; invoice=FT-12; amount=25000.50; reason=Yanlış tutar");
        all[6].Detail.ShouldBe("job=IS-001; item=Peşinat; invoice=FT-12; amount=100000.00; reason=Hatalı fatura");
        all.Skip(2).ShouldAllBe(e => e.ActorUserId == financeId);
        all.Skip(2).Select(e => e.EntityType).Distinct().ShouldBe(["Job"]);
    }

    [Fact]
    public async Task AC14_Backfill_ActorIsSistem()
    {
        var organization = await factory.CreateOrganizationAsync("sistem");
        var job = await factory.AddJobAsync(organization, 1000m, "Eski kazanım");
        await factory.AddJobEventAsync(organization, job, "JobCreated", "job=IS-001", actorId: null, at: _now.AddDays(-30));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var history = (await owner.GetJobAsync(job.Id)).GetProperty("history").EnumerateArray().ToList();

        var entry = history.ShouldHaveSingleItem();
        entry.GetProperty("event").GetString().ShouldBe("JobCreated");
        entry.GetProperty("by").ValueKind.ShouldBe(JsonValueKind.Null); // the UI says "Sistem"
    }

    [Fact]
    public async Task AC14_Database_RefusesUpdateDeleteTruncateOfJobEvents()
    {
        var organization = await factory.CreateOrganizationAsync("append-only");
        var job = await factory.AddJobAsync(organization, 1000m, "Değişmez");
        await factory.AddJobEventAsync(organization, job, "JobCreated", "job=IS-001", organization.OwnerId, _now);

        foreach (var sql in new[]
        {
            $"UPDATE event_logs SET detail = 'değişti' WHERE entity_id = '{job.Id}'",
            $"DELETE FROM event_logs WHERE entity_id = '{job.Id}'",
            "TRUNCATE event_logs",
        })
        {
            var attempt = async () => await ExecuteAsync(sql);
            var error = await Should.ThrowAsync<PostgresException>(attempt);
            error.MessageText.ShouldContain("append-only");
        }

        (await JobEventsAsync(job.Id)).ShouldHaveSingleItem().Detail.ShouldBe("job=IS-001");
    }

    [Fact]
    public async Task AC14_HistoryShowsLatestEntries()
    {
        var organization = await factory.CreateOrganizationAsync("history");
        var job = await factory.AddJobAsync(organization, 1000m, "Geçmişli");
        for (var i = 0; i < 35; i++)
        {
            await factory.AddJobEventAsync(organization, job, "PlanSaved", $"kayıt {i}", organization.OwnerId, _now.AddMinutes(i));
        }

        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var history = (await owner.GetJobAsync(job.Id)).GetProperty("history").EnumerateArray().ToList();

        history.Count.ShouldBe(30);
        history[0].GetProperty("detail").GetString().ShouldBe("kayıt 34"); // newest first
        history[^1].GetProperty("detail").GetString().ShouldBe("kayıt 5");
        history[0].GetProperty("by").GetProperty("id").GetGuid().ShouldBe(organization.OwnerId);
        history[0].GetProperty("by").GetProperty("fullName").GetString().ShouldStartWith("Owner");
    }

    private Task<List<CompanyScorecard.Domain.Entities.EventLog>> JobEventsAsync(Guid jobId) =>
        factory.QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().AsNoTracking().Where(e => e.EntityId == jobId).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(Ct));

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }
}
