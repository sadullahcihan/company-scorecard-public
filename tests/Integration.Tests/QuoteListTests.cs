using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-8: the pipeline list — filters, Turkish search, paging, count and total over all matches, age and expiry.</summary>
[Trait("Category", "Integration")]
public class QuoteListTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly string[] _openStatuses = ["DRAFT", "SENT", "REVISED_SENT"];
    private static readonly string[] _closedStatuses = ["WON", "LOST", "ABANDONED"];

    [Fact]
    public async Task AC8_FiltersStatusResponsibleAndTurkishSearch()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var owner = await factory.SignedInAsAsync(SeededUsers.KuzeyOwner);
        var sales = await factory.SignedInAsAsync(SeededUsers.KuzeySales);
        var viewer = await factory.SignedInAsAsync(SeededUsers.KuzeyViewer);
        var customerA = await CreateCustomerAsync(owner, "İstanbul Lojistik A.Ş.");
        var customerB = await CreateCustomerAsync(owner, "Çankırı Isıtma Ltd.");

        var draftTitle = await sales.CreateQuoteAsync(factory, customerB, "İSTANBUL depo çatısı", 1000m);
        var sentTitle = await sales.SentQuoteAsync(factory, customerB, "IŞIK direği", 2000m);
        var revisedByOwner = await owner.SentQuoteAsync(factory, customerA, "Kalıp işleri", 3000m);
        revisedByOwner = await (await owner.PostRevisionAsync(factory, revisedByOwner, 3500m)).ReadJsonAsync();
        var won = await sales.SentQuoteAsync(factory, customerB, "Kazanılan iş", 4000m);
        await sales.CloseQuoteAsync(won, "WON");
        var lost = await sales.SentQuoteAsync(factory, customerB, "Kaybedilen iş", 5000m);
        await sales.CloseQuoteAsync(lost, "LOST", "PRICE");
        var abandoned = await owner.CreateQuoteAsync(factory, customerB, "Vazgeçilen iş", 6000m);
        await owner.CloseQuoteAsync(abandoned, "ABANDONED");

        var ids = (JsonElement e) => e.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!).ToList();
        string[] open = ["İSTANBUL depo çatısı", "IŞIK direği", "Kalıp işleri"];
        string[] closed = ["Kazanılan iş", "Kaybedilen iş", "Vazgeçilen iş"];

        // Default is open; closed; all.
        ids(await GetListAsync(viewer, "")).ShouldBe(open, ignoreOrder: true);
        ids(await GetListAsync(viewer, "?status=open")).ShouldBe(open, ignoreOrder: true);
        ids(await GetListAsync(viewer, "?status=closed")).ShouldBe(closed, ignoreOrder: true);
        ids(await GetListAsync(viewer, "?status=all")).ShouldBe([.. open, .. closed], ignoreOrder: true);
        (await GetListAsync(viewer, "?status=all")).GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("status").GetString()).Distinct().ShouldBe([.. _openStatuses, .. _closedStatuses], ignoreOrder: true);

        // Responsible.
        var ownerId = await factory.UserIdAsync(SeededUsers.KuzeyOwner);
        var salesId = await factory.UserIdAsync(SeededUsers.KuzeySales);
        ids(await GetListAsync(viewer, $"?status=all&responsibleId={ownerId}")).ShouldBe(["Kalıp işleri", "Vazgeçilen iş"], ignoreOrder: true);
        ids(await GetListAsync(viewer, $"?responsibleId={salesId}")).ShouldBe(["İSTANBUL depo çatısı", "IŞIK direği"], ignoreOrder: true);
        ids(await GetListAsync(viewer, $"?responsibleId={Guid.NewGuid()}")).ShouldBeEmpty();

        // Turkish text search: İ/i and I/ı fold per Turkish rules, over title, number and customer.
        ids(await GetListAsync(viewer, "?search=istanbul")).ShouldBe(["İSTANBUL depo çatısı", "Kalıp işleri"], ignoreOrder: true); // title and customer "İstanbul Lojistik"
        ids(await GetListAsync(viewer, "?search=ISTANBUL")).ShouldBeEmpty("an undotted I is not the dotted İ in Turkish");
        ids(await GetListAsync(viewer, "?search=ışık")).ShouldBe(["IŞIK direği"]);
        ids(await GetListAsync(viewer, "?search=IŞIK")).ShouldBe(["IŞIK direği"]);
        ids(await GetListAsync(viewer, "?search=isik")).ShouldBeEmpty();
        ids(await GetListAsync(viewer, "?search=çankırı&status=all")).Count.ShouldBe(5); // customer title: every quote of customer B
        ids(await GetListAsync(viewer, "?search=%20kalıp%20")).ShouldBe(["Kalıp işleri"]); // trimmed
        var number = draftTitle.GetProperty("number").GetString()!;
        ids(await GetListAsync(viewer, $"?search={number.ToLowerInvariant()}")).ShouldBe(["İSTANBUL depo çatısı"]);
        ids(await GetListAsync(viewer, "?search=yokböyleşey&status=all")).ShouldBeEmpty();
        ids(await GetListAsync(viewer, "?search=%25")).ShouldBeEmpty("LIKE wildcards are plain characters");

        // Closed list items: no age, not expired; open: both.
        var closedItem = (await GetListAsync(viewer, "?status=closed")).GetProperty("items")[0];
        closedItem.GetProperty("ageDays").ValueKind.ShouldBe(JsonValueKind.Null);
        closedItem.GetProperty("isExpired").GetBoolean().ShouldBeFalse();
        var openItem = (await GetListAsync(viewer, "")).GetProperty("items").EnumerateArray().First(i => i.GetProperty("id").GetGuid() == sentTitle.GetProperty("id").GetGuid());
        openItem.GetProperty("ageDays").GetInt32().ShouldBe(0);
        openItem.GetProperty("customer").GetProperty("title").GetString().ShouldBe("Çankırı Isıtma Ltd.");
        openItem.GetProperty("responsible").GetProperty("fullName").GetString().ShouldBe("Deniz Aksoy");
        openItem.GetProperty("currentRevision").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC8_PagingCountAndTotal_CoverAllMatches()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var viewer = await factory.SignedInAsAsync(SeededUsers.BoreasViewer);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);

        // 55 open quotes, each one second after the other so "last changed" is a strict order; amounts with cents.
        var createdIds = new List<Guid>();
        for (var i = 1; i <= 55; i++)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(1));
            createdIds.Add((await sales.CreateQuoteAsync(factory, customerId, $"Sayfa {i:00}", 1000m + i + 0.37m)).GetProperty("id").GetGuid());
        }

        // The oracle is the database, not the API.
        var (oracleCount, oracleTotal) = await factory.QueryDatabaseAsync(async context =>
        {
            var open = context.Quotes.IgnoreQueryFilters().Where(q => q.OrganizationId == context.Organizations.Single(o => o.Name == SeededUsers.BoreasName).Id
                && (q.Status == CompanyScorecard.Domain.Enums.QuoteStatus.Draft || q.Status == CompanyScorecard.Domain.Enums.QuoteStatus.Sent || q.Status == CompanyScorecard.Domain.Enums.QuoteStatus.RevisedSent));
            return (await open.CountAsync(Ct), await open.SumAsync(q => q.Amount, Ct));
        });
        oracleCount.ShouldBeGreaterThanOrEqualTo(55);

        var page0 = await GetListAsync(viewer, "?pageIndex=0");
        var page1 = await GetListAsync(viewer, "?pageIndex=1");

        page0.GetProperty("items").GetArrayLength().ShouldBe(50);
        page0.GetProperty("size").GetInt32().ShouldBe(50);
        page0.GetProperty("index").GetInt32().ShouldBe(0);
        page0.GetProperty("count").GetInt32().ShouldBe(oracleCount);
        page0.GetProperty("totalAmount").GetDecimal().ShouldBe(oracleTotal);
        page0.GetProperty("pages").GetInt32().ShouldBe((int)Math.Ceiling(oracleCount / 50d));
        page0.GetProperty("hasPrevious").GetBoolean().ShouldBeFalse();
        page0.GetProperty("hasNext").GetBoolean().ShouldBeTrue();
        page1.GetProperty("items").GetArrayLength().ShouldBe(Math.Min(50, oracleCount - 50));
        page1.GetProperty("count").GetInt32().ShouldBe(oracleCount);
        page1.GetProperty("totalAmount").GetDecimal().ShouldBe(oracleTotal);
        page1.GetProperty("hasPrevious").GetBoolean().ShouldBeTrue();

        // Last changed first, across the pages, with nothing listed twice.
        var all = page0.GetProperty("items").EnumerateArray().Concat(page1.GetProperty("items").EnumerateArray()).ToList();
        var times = all.Select(i => i.GetProperty("lastChangedAt").GetDateTimeOffset()).ToList();
        times.ShouldBe(times.OrderByDescending(t => t).ToList());
        all.Select(i => i.GetProperty("id").GetGuid()).Distinct().Count().ShouldBe(all.Count);
        all[0].GetProperty("id").GetGuid().ShouldBe(createdIds[^1], "the newest change is first");

        // The total is the sum of every match, not of the 50 shown: a filter that matches few rows changes it.
        var narrowed = await GetListAsync(viewer, "?search=sayfa%2055");
        narrowed.GetProperty("count").GetInt32().ShouldBe(1);
        narrowed.GetProperty("totalAmount").GetDecimal().ShouldBe(1055.37m);

        // A page past the end is empty, not an error; the count stays.
        var beyond = await GetListAsync(viewer, "?pageIndex=40");
        beyond.GetProperty("items").GetArrayLength().ShouldBe(0);
        beyond.GetProperty("count").GetInt32().ShouldBe(oracleCount);
    }

    [Fact]
    public async Task AC8_ListQuery_ValidatesItsParameters()
    {
        var viewer = await factory.SignedInAsAsync(SeededUsers.BoreasViewer);

        await (await viewer.GetAsync("/api/quotes?status=won", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        await (await viewer.GetAsync("/api/quotes?pageIndex=-1", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        await (await viewer.GetAsync("/api/quotes?pageIndex=2147483647", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        await (await viewer.GetAsync($"/api/quotes?search={new string('a', 201)}", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await viewer.GetAsync("/api/quotes?responsibleId=not-a-guid", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AC8_AgeAndExpiry_AtIstanbulMidnight()
    {
        // The class shares one database (the paging test adds 55 quotes): look at this test's quotes only.
        const string OwnQuotes = "?search=G%C3%BCn%20s%C4%B1n%C4%B1r%C4%B1";
        // 23:59:59 on 6 December in Istanbul (UTC+3) ...
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 6, 20, 59, 59, TimeSpan.Zero));
        var sales = await factory.SignedInAsAsync(SeededUsers.BoreasSales);
        var customerId = await factory.FirstCustomerIdAsync(SeededUsers.BoreasName);
        var draft = await sales.CreateQuoteAsync(factory, customerId, "Gün sınırı taslak");
        var sent = await sales.SentQuoteAsync(factory, customerId, "Gün sınırı gönderilmiş");
        var validToday = await sales.PostAsJsonAsync(
            "/api/quotes", new { customerId, title = "Gün sınırı bugün biten", amount = 10m, validUntil = new DateOnly(2026, 12, 6) }, Ct);
        var endsToday = await validToday.ReadJsonAsync();
        await sales.SendQuoteAsync(endsToday);

        var beforeMidnight = (await GetListAsync(sales, OwnQuotes)).GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetGuid());
        foreach (var quote in new[] { draft, sent, endsToday })
        {
            var item = beforeMidnight[quote.GetProperty("id").GetGuid()];
            item.GetProperty("ageDays").GetInt32().ShouldBe(0);
            item.GetProperty("isExpired").GetBoolean().ShouldBeFalse();
        }

        // ... one second later it is 00:00:00 on 7 December there.
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        var afterMidnight = (await GetListAsync(sales, OwnQuotes)).GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetGuid());
        foreach (var quote in new[] { draft, sent })
        {
            var item = afterMidnight[quote.GetProperty("id").GetGuid()];
            item.GetProperty("ageDays").GetInt32().ShouldBe(1, "the age counts local days since the sending (a draft: creation)");
            item.GetProperty("isExpired").GetBoolean().ShouldBeFalse("valid for 30 more days");
        }

        var expired = afterMidnight[endsToday.GetProperty("id").GetGuid()];
        expired.GetProperty("isExpired").GetBoolean().ShouldBeTrue("its validity date, 6 December, has passed");
        expired.GetProperty("ageDays").GetInt32().ShouldBe(1);
        expired.GetProperty("status").GetString().ShouldBe("SENT", "expiry is a tag, the status does not change");

        // The detail agrees with the list, and a closed quote shows neither age nor expiry.
        var detail = await sales.GetQuoteAsync(endsToday.GetProperty("id").GetGuid());
        detail.GetProperty("isExpired").GetBoolean().ShouldBeTrue();
        var closed = await (await sales.CloseQuoteAsync(detail, "ABANDONED")).ReadJsonAsync();
        closed.GetProperty("ageDays").ValueKind.ShouldBe(JsonValueKind.Null);
        closed.GetProperty("isExpired").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task CB13_LostReason_OnlyOnLostRows()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var organization = await factory.CreateOrganizationAsync("cb13-reasons"); // its own organization: the shared ones keep their lists
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var customer = organization.CustomerId;
        var lostPrice = await sales.SentQuoteAsync(factory, customer, "CB13 kayıp fiyat", 1000m);
        await sales.CloseQuoteAsync(lostPrice, "LOST", "PRICE");
        var lostOther = await sales.SentQuoteAsync(factory, customer, "CB13 kayıp diğer", 1100m);
        await sales.CloseQuoteAsync(lostOther, "LOST", "OTHER");
        var won = await sales.SentQuoteAsync(factory, customer, "CB13 kazanılan", 1200m);
        await sales.CloseQuoteAsync(won, "WON");
        var abandoned = await owner.CreateQuoteAsync(factory, customer, "CB13 vazgeçilen", 1300m);
        await owner.CloseQuoteAsync(abandoned, "ABANDONED");
        var open = await sales.SentQuoteAsync(factory, customer, "CB13 açık", 1400m);

        // A stray reason on a row that is not lost (legacy or hand-edited data) is never exposed.
        var strayId = abandoned.GetProperty("id").GetGuid();
        await factory.QueryDatabaseAsync(async context =>
            await context.Quotes.IgnoreQueryFilters().Where(q => q.Id == strayId)
                .ExecuteUpdateAsync(set => set.SetProperty(q => q.LostReason, CompanyScorecard.Domain.Enums.LostReason.Price), Ct));

        var items = (await GetListAsync(owner, "?status=all&search=CB13")).GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("title").GetString()!);
        items["CB13 kayıp fiyat"].GetProperty("lostReason").GetString().ShouldBe("PRICE");
        items["CB13 kayıp diğer"].GetProperty("lostReason").GetString().ShouldBe("OTHER");
        items["CB13 kazanılan"].GetProperty("lostReason").ValueKind.ShouldBe(JsonValueKind.Null);
        items["CB13 vazgeçilen"].GetProperty("lostReason").ValueKind.ShouldBe(JsonValueKind.Null);
        items["CB13 açık"].GetProperty("lostReason").ValueKind.ShouldBe(JsonValueKind.Null);
        open.GetProperty("status").GetString().ShouldBe("SENT");
    }

    [Fact]
    public async Task CB13_LostReason_SameForEveryReaderRole()
    {
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var organization = await factory.CreateOrganizationAsync("cb13-roles");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var viewer = await factory.SignedInAsync(organization.ViewerEmail);
        var customer = organization.CustomerId;
        var lost = await sales.SentQuoteAsync(factory, customer, "CB13 rol kayıp", 2000m);
        await sales.CloseQuoteAsync(lost, "LOST", "COMPETITOR");

        foreach (var reader in new[] { owner, sales, finance, viewer })
        {
            var item = (await GetListAsync(reader, "?status=closed&search=CB13 rol")).GetProperty("items").EnumerateArray().Single();
            item.GetProperty("lostReason").GetString().ShouldBe("COMPETITOR");
        }
    }

    private async Task<Guid> CreateCustomerAsync(HttpClient client, string title) =>
        (await (await client.PostAsJsonAsync("/api/customers", new { title, contact = (string?)null }, Ct)).ReadJsonAsync()).GetProperty("id").GetGuid();

    private static async Task<JsonElement> GetListAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/quotes{query}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.ReadJsonAsync();
    }
}
