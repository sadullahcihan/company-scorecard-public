using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-4, AC-5, AC-6: draft, send, revisions, closing.</summary>
[Trait("Category", "Integration")]
public class QuoteLifecycleTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string ClosedMessage = "Kapanmış teklif değiştirilemez.";

    [Fact]
    public async Task AC4_DraftEdit_OverwritesR0_SendSetsSentAndStartsAge()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customers = (await factory.CustomersOfAsync(SeededUsers.BoreasName)).OrderBy(c => c.Title, StringComparer.Ordinal).ToList();
        var draft = await sales.CreateQuoteAsync(factory, customers[0].Id, "İlk başlık", 1000m);
        var id = draft.GetProperty("id").GetGuid();

        // Editing the draft overwrites R0: still one revision, the new terms.
        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var edit = await sales.PutAsJsonAsync(
            $"/api/quotes/{id}",
            new { customerId = customers[1].Id, title = "Yeni başlık", amount = 2500.75m, validUntil = factory.LocalDatePlus(45), scopeNote = "Yeni kapsam", version = draft.GetProperty("version").GetUInt32() },
            Ct);

        edit.StatusCode.ShouldBe(HttpStatusCode.OK, await edit.Content.ReadAsStringAsync(Ct));
        var edited = await edit.ReadJsonAsync();
        edited.GetProperty("status").GetString().ShouldBe("DRAFT");
        edited.GetProperty("title").GetString().ShouldBe("Yeni başlık");
        edited.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(customers[1].Id);
        edited.GetProperty("version").GetUInt32().ShouldNotBe(draft.GetProperty("version").GetUInt32());
        var revisions = edited.GetProperty("revisions").EnumerateArray().ToList();
        revisions.Count.ShouldBe(1);
        revisions[0].GetProperty("number").GetInt32().ShouldBe(0);
        revisions[0].GetProperty("amount").GetDecimal().ShouldBe(2500.75m);
        revisions[0].GetProperty("scopeNote").GetString().ShouldBe("Yeni kapsam");
        (await factory.RevisionsOfAsync(id)).ShouldBeEmpty("a draft's R0 lives on the quote row");

        // Mark as sent: SENT, the sending date, the age starts.
        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var sentResponse = await sales.SendQuoteAsync(edited);
        sentResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await sentResponse.Content.ReadAsStringAsync(Ct));
        var sent = await sentResponse.ReadJsonAsync();
        sent.GetProperty("status").GetString().ShouldBe("SENT");
        sent.GetProperty("sentAt").GetDateTimeOffset().ShouldBe(factory.Clock.GetUtcNow());
        sent.GetProperty("ageDays").GetInt32().ShouldBe(0);
        var stored = await factory.RevisionsOfAsync(id);
        stored.Select(r => (r.Number, r.Amount)).ShouldBe([(0, 2500.75m)]);

        // Three days later (a fresh token, issued by the moved clock) the age is 3.
        factory.Clock.Advance(TimeSpan.FromDays(3));
        sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        (await sales.GetQuoteAsync(id)).GetProperty("ageDays").GetInt32().ShouldBe(3);

        // A sent quote is no longer edited in place and cannot be sent twice.
        var editSent = await sales.PutAsJsonAsync(
            $"/api/quotes/{id}",
            new { customerId = customers[1].Id, title = "x", amount = 1m, validUntil = factory.LocalDatePlus(40), version = sent.GetProperty("version").GetUInt32() },
            Ct);
        await editSent.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        await (await sales.SendQuoteAsync(sent)).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AC5_RevisionOnSentQuote_AppendsNextAndKeepsEarlier()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var sent = await sales.SentQuoteAsync(factory, customerId, "Revizyonlu", 1000m);
        var id = sent.GetProperty("id").GetGuid();

        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var firstResponse = await sales.PostRevisionAsync(factory, sent, 1200m, "Kapsam genişledi");
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await firstResponse.Content.ReadAsStringAsync(Ct));
        var first = await firstResponse.ReadJsonAsync();
        first.GetProperty("status").GetString().ShouldBe("REVISED_SENT");
        first.GetProperty("currentRevision").GetInt32().ShouldBe(1);
        first.GetProperty("amount").GetDecimal().ShouldBe(1200m);

        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var secondResponse = await sales.PostRevisionAsync(factory, first, 900m, "İndirim");
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var second = await secondResponse.ReadJsonAsync();
        second.GetProperty("status").GetString().ShouldBe("REVISED_SENT");
        second.GetProperty("currentRevision").GetInt32().ShouldBe(2);

        var chain = second.GetProperty("revisions").EnumerateArray().ToList();
        chain.Select(r => r.GetProperty("number").GetInt32()).ShouldBe([0, 1, 2]);
        chain.Select(r => r.GetProperty("amount").GetDecimal()).ShouldBe([1000m, 1200m, 900m]);
        chain.Select(r => r.GetProperty("changeNote").ValueKind == JsonValueKind.Null ? null : r.GetProperty("changeNote").GetString()).ShouldBe([null, "Kapsam genişledi", "İndirim"]);
        chain.Select(r => r.GetProperty("isCurrent").GetBoolean()).ShouldBe([false, false, true]);
        chain[0].GetProperty("createdBy").GetProperty("fullName").GetString().ShouldBe("Burcu Demir");

        // The stored earlier revisions are exactly what they were when written.
        (await factory.RevisionsOfAsync(id)).Select(r => (r.Number, r.Amount, r.ChangeNote)).ShouldBe(
            [(0, 1000m, (string?)null), (1, 1200m, "Kapsam genişledi"), (2, 900m, "İndirim")]);

        // The first revision's snapshot in the chain is unchanged by the second.
        var afterwards = await sales.GetQuoteAsync(id);
        afterwards.GetProperty("revisions")[1].GetProperty("amount").GetDecimal().ShouldBe(1200m);
    }

    [Fact]
    public async Task AC5_RevisionWithoutNote_IsRefused()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var sent = await sales.SentQuoteAsync(factory, customerId, "Notsuz", 1000m);
        var id = sent.GetProperty("id").GetGuid();

        foreach (var note in new string?[] { null, "", "   " })
        {
            var response = await sales.PostRevisionAsync(factory, sent, 1500m, note);

            await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
            var errors = await response.FieldErrorsAsync();
            errors["ChangeNote"].ShouldBe(["Değişiklik notu gerekli."]);
        }

        (await factory.RevisionsOfAsync(id)).Count.ShouldBe(1);
        (await sales.GetQuoteAsync(id)).GetProperty("status").GetString().ShouldBe("SENT");
    }

    [Fact]
    public async Task AC5_RevisionOnDraft_IsRefused_AndRevisionValidityIsNotBeforeToday()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var draft = await sales.CreateQuoteAsync(factory, customerId);

        await (await sales.PostRevisionAsync(factory, draft, 2000m)).ShouldBeProblemAsync(HttpStatusCode.BadRequest);

        var sent = await sales.SentQuoteAsync(factory, customerId);
        var past = await sales.PostAsJsonAsync(
            $"/api/quotes/{sent.GetProperty("id").GetGuid()}/revisions",
            new { amount = 10m, validUntil = factory.LocalDatePlus(-1), changeNote = "x", version = sent.GetProperty("version").GetUInt32() },
            Ct);
        await past.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await past.FieldErrorsAsync()).Keys.ShouldBe(["ValidUntil"]);
    }

    [Fact]
    public async Task AC6_Won_KeepsCurrentAmountAsContract()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var sent = await sales.SentQuoteAsync(factory, customerId, "Kazanılacak", 1000m);
        var revised = await (await sales.PostRevisionAsync(factory, sent, 1750.25m)).ReadJsonAsync();

        var response = await sales.CloseQuoteAsync(revised, "WON");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var won = await response.ReadJsonAsync();
        won.GetProperty("status").GetString().ShouldBe("WON");
        won.GetProperty("contractAmount").GetDecimal().ShouldBe(1750.25m);
        won.GetProperty("closedAt").GetDateTimeOffset().ShouldBe(factory.Clock.GetUtcNow());
        won.GetProperty("closedBy").GetProperty("fullName").GetString().ShouldBe("Burcu Demir");
        won.GetProperty("ageDays").ValueKind.ShouldBe(JsonValueKind.Null);
        won.GetProperty("isExpired").GetBoolean().ShouldBeFalse();
        won.GetProperty("lostReason").ValueKind.ShouldBe(JsonValueKind.Null);
        (await factory.QuotesOfAsync(SeededUsers.BoreasName)).Single(q => q.Id == won.GetProperty("id").GetGuid()).ContractAmount.ShouldBe(1750.25m);
    }

    [Fact]
    public async Task AC6_LostNeedsReason_AbandonedNeedsNone()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        // Lost without a reason, or with an unknown one: refused, the quote stays open.
        var toLose = await sales.SentQuoteAsync(factory, customerId, "Kaybedilecek");
        var noReason = await sales.CloseQuoteAsync(toLose, "LOST");
        await noReason.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await noReason.FieldErrorsAsync())["LostReason"].ShouldBe(["Kaybedilen teklif için neden seçilmeli."]);
        await (await sales.CloseQuoteAsync(toLose, "LOST", "BUDGET")).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await sales.GetQuoteAsync(toLose.GetProperty("id").GetGuid())).GetProperty("status").GetString().ShouldBe("SENT");

        // Each of the four reasons closes it as lost, with the optional note.
        foreach (var reason in new[] { "PRICE", "COMPETITOR", "TIMING", "OTHER" })
        {
            var quote = await sales.SentQuoteAsync(factory, customerId, $"Kayıp {reason}");
            var response = await sales.CloseQuoteAsync(quote, "LOST", reason, "Müşteri notu");
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
            var lost = await response.ReadJsonAsync();
            lost.GetProperty("status").GetString().ShouldBe("LOST");
            lost.GetProperty("lostReason").GetString().ShouldBe(reason);
            lost.GetProperty("lostNote").GetString().ShouldBe("Müşteri notu");
            lost.GetProperty("contractAmount").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        // Abandoned needs no reason — from SENT, from REVISED_SENT and from DRAFT.
        var sent = await sales.SentQuoteAsync(factory, customerId, "Vazgeçilecek 1");
        var abandonedSent = await sales.CloseQuoteAsync(sent, "ABANDONED");
        abandonedSent.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await abandonedSent.ReadJsonAsync()).GetProperty("status").GetString().ShouldBe("ABANDONED");

        var revised = await (await sales.PostRevisionAsync(factory, await sales.SentQuoteAsync(factory, customerId, "Vazgeçilecek 2"), 5m)).ReadJsonAsync();
        (await sales.CloseQuoteAsync(revised, "ABANDONED")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var draft = await sales.CreateQuoteAsync(factory, customerId, "Vazgeçilecek 3");
        var abandonedDraft = await sales.CloseQuoteAsync(draft, "ABANDONED");
        abandonedDraft.StatusCode.ShouldBe(HttpStatusCode.OK);
        var abandoned = await abandonedDraft.ReadJsonAsync();
        abandoned.GetProperty("status").GetString().ShouldBe("ABANDONED");
        abandoned.GetProperty("revisions").GetArrayLength().ShouldBe(1);
        (await factory.RevisionsOfAsync(abandoned.GetProperty("id").GetGuid())).Select(r => r.Number).ShouldBe([0], "R0 is written when the draft leaves DRAFT");
    }

    [Theory]
    [InlineData("WON")]
    [InlineData("LOST")]
    public async Task AC6_DraftCannotBeWonOrLost(string outcome)
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var draft = await sales.CreateQuoteAsync(factory, customerId, "Taslak kapanmaz");

        var response = await sales.CloseQuoteAsync(draft, outcome, outcome == "LOST" ? "PRICE" : null);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await sales.GetQuoteAsync(draft.GetProperty("id").GetGuid())).GetProperty("status").GetString().ShouldBe("DRAFT");
    }

    [Theory]
    [InlineData("WON")]
    [InlineData("LOST")]
    [InlineData("ABANDONED")]
    public async Task AC6_ClosedQuote_RefusesEveryChange(string outcome)
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var sent = await sales.SentQuoteAsync(factory, customerId, $"Kapalı {outcome}");
        var closed = await (await sales.CloseQuoteAsync(sent, outcome, outcome == "LOST" ? "TIMING" : null)).ReadJsonAsync();
        var id = closed.GetProperty("id").GetGuid();
        var version = closed.GetProperty("version").GetUInt32();
        var eventsBefore = (await factory.EventsOfAsync(id)).Count;
        var revisionsBefore = (await factory.RevisionsOfAsync(id)).Count;

        var attempts = new[]
        {
            await sales.PutAsJsonAsync($"/api/quotes/{id}", new { customerId, title = "x", amount = 1m, validUntil = factory.LocalDatePlus(10), version }, Ct),
            await sales.SendQuoteAsync(closed),
            await sales.PostRevisionAsync(factory, closed, 5m),
            await sales.CloseQuoteAsync(closed, "ABANDONED"),
            await sales.CloseQuoteAsync(closed, "WON"),
        };

        foreach (var attempt in attempts)
        {
            await attempt.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
            (await attempt.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(ClosedMessage);
        }

        var unchanged = await sales.GetQuoteAsync(id);
        unchanged.GetProperty("status").GetString().ShouldBe(outcome);
        unchanged.GetProperty("version").GetUInt32().ShouldBe(version);
        (await factory.EventsOfAsync(id)).Count.ShouldBe(eventsBefore);
        (await factory.RevisionsOfAsync(id)).Count.ShouldBe(revisionsBefore);
    }

    [Fact]
    public async Task AC6_WireNames_AreCaseInsensitiveButNotNumbers()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var sent = await sales.SentQuoteAsync(factory, customerId, "Adlar");

        await (await sales.CloseQuoteAsync(sent, "1")).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        await (await sales.CloseQuoteAsync(sent, "REVISED_SENT")).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await sales.CloseQuoteAsync(sent, "won")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task EnumsOnTheWire_AreScreamingSnakeCase_AndRoleStaysPascal()
    {
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var revised = await (await sales.PostRevisionAsync(factory, await sales.SentQuoteAsync(factory, customerId, "Tel"), 1m)).ReadJsonAsync();

        revised.GetProperty("status").GetString().ShouldBe("REVISED_SENT");
        (await (await sales.GetAsync("/api/me", Ct)).ReadJsonAsync()).GetProperty("role").GetString().ShouldBe("Sales");
    }
}
