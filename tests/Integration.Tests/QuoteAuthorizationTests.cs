using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-10 (authorization): Finance and Viewer read the pipeline and details but every write gets 403.</summary>
[Trait("Category", "Integration")]
public class QuoteAuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    public static TheoryData<string> ReadOnlyUsers() => new(SeededUsers.BoreasFinance, SeededUsers.BoreasViewer);

    [Theory]
    [MemberData(nameof(ReadOnlyUsers))]
    public async Task AC10_FinanceAndViewer_ReadButWritesGet403(string email)
    {
        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var draft = await owner.CreateQuoteAsync(factory, customerId, $"Salt okunur {email}");
        var sent = await owner.SentQuoteAsync(factory, customerId, $"Gönderilmiş {email}");
        var reader = await factory.SignedInAsAsync(email);

        // Reads: list, detail by id and number, responsibles, customers.
        var list = await reader.GetAsync("/api/quotes?status=all", Ct);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await list.ReadJsonAsync()).GetProperty("count").GetInt32().ShouldBeGreaterThanOrEqualTo(2);
        (await reader.GetAsync($"/api/quotes/{draft.GetProperty("id").GetGuid()}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await reader.GetAsync($"/api/quotes/by-number/{sent.GetProperty("number").GetString()}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var responsibles = await reader.GetAsync("/api/quotes/responsibles", Ct);
        responsibles.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await responsibles.ReadJsonAsync()).EnumerateArray().Select(r => r.GetProperty("fullName").GetString()).ShouldBe(["Burcu Demir", "Selim Aydın"]);
        (await reader.GetAsync("/api/customers", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Writes: every one is 403 — also with an invalid body (authorization answers before validation).
        var draftId = draft.GetProperty("id").GetGuid();
        var sentId = sent.GetProperty("id").GetGuid();
        var draftVersion = draft.GetProperty("version").GetUInt32();
        var sentVersion = sent.GetProperty("version").GetUInt32();
        var validUntil = factory.LocalDatePlus(30);
        var attempts = new[]
        {
            await reader.PostAsJsonAsync("/api/quotes", new { customerId, title = "Yetkisiz", amount = 10m, validUntil }, Ct),
            await reader.PostAsJsonAsync("/api/quotes", new { title = "" }, Ct),
            await reader.PutAsJsonAsync($"/api/quotes/{draftId}", new { customerId, title = "Değişti", amount = 1m, validUntil, version = draftVersion }, Ct),
            await reader.PostAsJsonAsync($"/api/quotes/{draftId}/send", new { version = draftVersion }, Ct),
            await reader.PostAsJsonAsync($"/api/quotes/{sentId}/revisions", new { amount = 99m, validUntil, changeNote = "x", version = sentVersion }, Ct),
            await reader.PostAsJsonAsync($"/api/quotes/{sentId}/close", new { outcome = "WON", version = sentVersion }, Ct),
            await reader.PostAsJsonAsync($"/api/quotes/{sentId}/close", new { outcome = "nonsense" }, Ct),
            await reader.PostAsJsonAsync("/api/customers", new { title = "Yetkisiz Müşteri", contact = (string?)null }, Ct),
            await reader.PutAsJsonAsync($"/api/customers/{customerId}", new { title = "Değişti", contact = (string?)null }, Ct),
            await reader.DeleteAsync($"/api/customers/{customerId}", Ct),
        };

        foreach (var attempt in attempts)
        {
            await attempt.ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        }

        // Nothing changed.
        var draftAfter = await owner.GetQuoteAsync(draftId);
        draftAfter.GetProperty("title").GetString().ShouldBe($"Salt okunur {email}");
        draftAfter.GetProperty("status").GetString().ShouldBe("DRAFT");
        draftAfter.GetProperty("version").GetUInt32().ShouldBe(draftVersion);
        var sentAfter = await owner.GetQuoteAsync(sentId);
        sentAfter.GetProperty("status").GetString().ShouldBe("SENT");
        sentAfter.GetProperty("version").GetUInt32().ShouldBe(sentVersion);
        (await factory.RevisionsOfAsync(sentId)).Count.ShouldBe(1);
        (await factory.CustomersOfAsync(SeededUsers.BoreasName)).ShouldNotContain(c => c.Title == "Yetkisiz Müşteri");
    }

    [Fact]
    public async Task AC10_SalesAndOwner_CanWrite()
    {
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        foreach (var email in new[] { SeededUsers.BoreasSales, SeededUsers.BoreasOwner })
        {
            var client = await factory.SignedInAsAsync(email);
            (await client.PostQuoteAsync(factory, customerId)).StatusCode.ShouldBe(HttpStatusCode.Created, email);
        }
    }

    [Fact]
    public async Task AC10_NoToken_Gets401()
    {
        var anonymous = factory.CreateClient();

        await (await anonymous.GetAsync("/api/quotes", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await anonymous.PostAsJsonAsync("/api/quotes", new { title = "x" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }
}
