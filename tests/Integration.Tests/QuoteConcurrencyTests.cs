using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-7: two changes at once — one wins, the other gets 409, and no revision number repeats.</summary>
[Trait("Category", "Integration")]
public class QuoteConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string ConflictDetail = "Teklif bu arada değişti. Yenileyip yeniden deneyin.";

    [Fact]
    public async Task AC7_ParallelRevisions_OneSucceedsOther409_NoDuplicateNumber()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var sent = await sales.SentQuoteAsync(factory, customerId, "Yarış", 1000m);
        var id = sent.GetProperty("id").GetGuid();
        var eventsBefore = (await factory.EventsOfAsync(id)).Count;

        // Six writers (two users) all read version V and all try to add the next revision.
        var clients = new[] { sales, owner, sales, owner, sales, owner };
        var responses = await Task.WhenAll(clients.Select((client, i) => client.PostRevisionAsync(factory, sent, 2000m + i, $"Not {i}")));

        var statuses = responses.Select(r => r.StatusCode).ToList();
        statuses.Count(s => s == HttpStatusCode.Created).ShouldBe(1, string.Join(",", statuses));
        statuses.Count(s => s == HttpStatusCode.Conflict).ShouldBe(5, string.Join(",", statuses));
        foreach (var conflict in responses.Where(r => r.StatusCode == HttpStatusCode.Conflict))
        {
            await conflict.ShouldBeProblemAsync(HttpStatusCode.Conflict);
            var problem = await conflict.ReadJsonAsync();
            problem.GetProperty("title").GetString().ShouldBe("Conflict");
            problem.GetProperty("detail").GetString().ShouldBe(ConflictDetail);
        }

        // No duplicate revision number; exactly R0 and R1; one revision event, written by the winner only.
        var revisions = await factory.RevisionsOfAsync(id);
        revisions.Select(r => r.Number).ShouldBe([0, 1]);
        (await factory.EventsOfAsync(id)).Count.ShouldBe(eventsBefore + 1);
        var current = await sales.GetQuoteAsync(id);
        current.GetProperty("currentRevision").GetInt32().ShouldBe(1);
        current.GetProperty("revisions").GetArrayLength().ShouldBe(2);
    }

    [Fact]
    public async Task AC7_StaleVersion_Gets409ChangedInTheMeantime()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var draft = await sales.CreateQuoteAsync(factory, customerId, "Bayat", 1000m);
        var id = draft.GetProperty("id").GetGuid();
        var staleVersion = draft.GetProperty("version").GetUInt32();

        // Someone else edits the draft first.
        var edit = await sales.PutAsJsonAsync(
            $"/api/quotes/{id}",
            new { customerId, title = "Başkasının düzenlemesi", amount = 1100m, validUntil = factory.LocalDatePlus(30), version = staleVersion },
            Ct);
        edit.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Our edit, send and close — all with the old version — are refused and change nothing.
        var staleEdit = await sales.PutAsJsonAsync(
            $"/api/quotes/{id}",
            new { customerId, title = "Benim düzenlemem", amount = 1m, validUntil = factory.LocalDatePlus(30), version = staleVersion },
            Ct);
        var staleSend = await sales.PostAsJsonAsync($"/api/quotes/{id}/send", new { version = staleVersion }, Ct);
        var staleClose = await sales.PostAsJsonAsync($"/api/quotes/{id}/close", new { outcome = "ABANDONED", version = staleVersion }, Ct);

        foreach (var response in new[] { staleEdit, staleSend, staleClose })
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Conflict);
            (await response.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(ConflictDetail);
        }

        var current = await sales.GetQuoteAsync(id);
        current.GetProperty("title").GetString().ShouldBe("Başkasının düzenlemesi");
        current.GetProperty("status").GetString().ShouldBe("DRAFT");
        (await factory.RevisionsOfAsync(id)).ShouldBeEmpty();
        (await factory.EventsOfAsync(id)).Count.ShouldBe(1, "only the creation was logged; refused writes leave no trace");
    }

    [Fact]
    public async Task AC7_StaleEditWithIdenticalValues_IsStillRefused()
    {
        // Even when the stale edit would not change a value, the version decides (the quote row is always written).
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var draft = await sales.CreateQuoteAsync(factory, customerId, "Aynı değerler", 1000m);
        var id = draft.GetProperty("id").GetGuid();
        var body = (uint version) => new { customerId, title = "Aynı değerler", amount = 1000m, validUntil = draft.GetProperty("validUntil").GetString(), scopeNote = "Kapsam notu", version };

        (await sales.PutAsJsonAsync($"/api/quotes/{id}", body(draft.GetProperty("version").GetUInt32()), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var stale = await sales.PutAsJsonAsync($"/api/quotes/{id}", body(draft.GetProperty("version").GetUInt32()), Ct);

        await stale.ShouldBeProblemAsync(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AC7_MissingVersion_IsAFieldError_NotAConflict()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var draft = await sales.CreateQuoteAsync(factory, customerId);

        var response = await sales.PostAsJsonAsync($"/api/quotes/{draft.GetProperty("id").GetGuid()}/send", new { }, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync()).Keys.ShouldBe(["Version"]);
    }
}
