using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-3 (plan items are validated per field) and AC-4 (the plan equals the contract to the kuruş) at the API.</summary>
[Trait("Category", "Integration")]
public class JobPlanTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    public static TheoryData<string, string, string, string> InvalidPlans() => new()
    {
        { "name missing", """[{"type":"INSTALLMENT","expectedDate":"2026-12-31","amount":1000}]""", "items[0].name", "Kalem adı gerekli." },
        { "name blank", """[{"name":"  ","type":"INSTALLMENT","expectedDate":"2026-12-31","amount":1000}]""", "items[0].name", "Kalem adı gerekli." },
        { "name 101 characters", $$"""[{"name":"{{new string('a', 101)}}","type":"INSTALLMENT","expectedDate":"2026-12-31","amount":1000}]""", "items[0].name", "Kalem adı en fazla 100 karakter olabilir." },
        { "type missing", """[{"name":"Peşinat","expectedDate":"2026-12-31","amount":1000}]""", "items[0].type", "Kalem türü Taksit veya Hakediş olmalı." },
        { "type unknown", """[{"name":"Peşinat","type":"AYLIK","expectedDate":"2026-12-31","amount":1000}]""", "items[0].type", "Kalem türü Taksit veya Hakediş olmalı." },
        { "date missing", """[{"name":"Peşinat","type":"INSTALLMENT","amount":1000}]""", "items[0].expectedDate", "Beklenen tarih gerekli." },
        { "amount missing", """[{"name":"Peşinat","type":"INSTALLMENT","expectedDate":"2026-12-31"}]""", "items[0].amount", "Tutar geçerli bir sayı olmalı." },
        { "amount text", """[{"name":"Peşinat","type":"INSTALLMENT","expectedDate":"2026-12-31","amount":"bin"}]""", "items[0].amount", "Tutar geçerli bir sayı olmalı." },
        { "amount zero", """[{"name":"Peşinat","type":"INSTALLMENT","expectedDate":"2026-12-31","amount":0}]""", "items[0].amount", "Tutar sıfırdan büyük olmalı." },
        { "amount negative", """[{"name":"Peşinat","type":"INSTALLMENT","expectedDate":"2026-12-31","amount":-5}]""", "items[0].amount", "Tutar sıfırdan büyük olmalı." },
        { "amount over the maximum", """[{"name":"Peşinat","type":"INSTALLMENT","expectedDate":"2026-12-31","amount":1000000000}]""", "items[0].amount", "Tutar en fazla 999.999.999,99 olabilir." },
        { "amount three decimals", """[{"name":"Peşinat","type":"INSTALLMENT","expectedDate":"2026-12-31","amount":10.001}]""", "items[0].amount", "Tutar en fazla iki ondalık basamak içerebilir." },
        { "items missing", "null", "items", "Plan kalemleri gerekli." },
    };

    [Theory]
    [MemberData(nameof(InvalidPlans))]
    public async Task AC3_InvalidPlanItem_Returns400WithMessagePerField(string caseName, string itemsJson, string property, string message)
    {
        var organization = await factory.CreateOrganizationAsync("plan-invalid");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var version = await owner.VersionOfAsync(job.Id);

        var response = await owner.PutRawAsync($"/api/jobs/{job.Id}/plan", $$"""{"items":{{itemsJson}},"version":{{version}}}""");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, caseName);
        var errors = await response.FieldErrorsAsync();
        errors.ShouldContainKey(property, caseName);
        errors[property].ShouldContain(message, caseName);
        (await owner.GetJobAsync(job.Id)).GetProperty("hasPlan").GetBoolean().ShouldBeFalse(caseName);
    }

    [Fact]
    public async Task AC3_InvalidPlanItem_SixtyOneItems_AndEveryBadItemAtOnce()
    {
        var organization = await factory.CreateOrganizationAsync("plan-limits");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var tooMany = await owner.SavePlanAsync(job.Id, Enumerable.Range(0, 61).Select(i => Item($"Kalem {i}", 1m)).ToArray());
        tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooMany.FieldErrorsAsync())["items"].ShouldBe(["Planda en fazla 60 kalem olabilir."]);

        var sixty = await owner.SavePlanAsync(job.Id, Enumerable.Range(0, 60).Select(i => Item($"Kalem {i}", i == 0 ? 941m : 1m)).ToArray());
        sixty.StatusCode.ShouldBe(HttpStatusCode.OK, await sixty.Content.ReadAsStringAsync(Ct)); // 941 + 59 × 1 = 1000

        // Several bad items are reported together, each under its own index.
        var several = await owner.SavePlanAsync(job.Id, [Item("", 1m), Item("Geçerli", 500m), Item("Kötü tutar", 0m)]);
        several.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = await several.FieldErrorsAsync();
        errors.Keys.Order(StringComparer.Ordinal).ShouldBe(["items[0].name", "items[2].amount"]);
    }

    [Fact]
    public async Task AC4_PlanOneKurusOff_Is400NamingDifference_NothingSaved()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("plan-off");
        var job = await factory.AddJobAsync(organization, 100000.00m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var short1 = await owner.SavePlanAsync(job.Id, [Item("Peşinat", 50000m), Item("Bakiye", 49999.99m)]);
        var over1 = await owner.SavePlanAsync(job.Id, [Item("Peşinat", 50000m), Item("Bakiye", 50000.01m)]);
        var short40k = await owner.SavePlanAsync(job.Id, [Item("Tek", 60000m)]);

        await short1.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await short1.ReadJsonAsync()).GetProperty("detail").GetString()!.ShouldContain("₺0,01 eksik");
        (await over1.ReadJsonAsync()).GetProperty("detail").GetString()!.ShouldContain("₺0,01 fazla");
        over1.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await short40k.ReadJsonAsync()).GetProperty("detail").GetString()!.ShouldContain("₺40.000,00 eksik");

        // Nothing was saved: no item, no event, the version did not move.
        var detail = await owner.GetJobAsync(job.Id);
        detail.GetProperty("hasPlan").GetBoolean().ShouldBeFalse();
        detail.GetProperty("planItems").GetArrayLength().ShouldBe(0);
        detail.GetProperty("history").EnumerateArray().ShouldNotContain(h => h.GetProperty("event").GetString() == "PlanSaved");
    }

    [Fact]
    public async Task AC4_PlanEqualToContract_SavesInOneStep()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("plan-ok");
        var job = await factory.AddJobAsync(organization, 395000.00m);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var before = await finance.VersionOfAsync(job.Id);

        var saved = await finance.SavedPlanAsync(
            job.Id,
            Item("Hakediş 1", 100000m, "2027-02-15", "PROGRESS_PAYMENT"),
            Item("Peşinat", 118500m, "2026-12-20"),
            Item("Bakiye", 176500m, "2027-04-01"));

        saved.GetProperty("hasPlan").GetBoolean().ShouldBeTrue();
        saved.GetProperty("planAmount").GetDecimal().ShouldBe(395000m);
        saved.GetProperty("planDifference").GetDecimal().ShouldBe(0m);
        saved.GetProperty("version").GetUInt32().ShouldNotBe(before);
        var items = saved.GetProperty("planItems").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("name").GetString()).ShouldBe(["Peşinat", "Hakediş 1", "Bakiye"]); // by expected date
        items.ShouldAllBe(i => i.GetProperty("state").GetString() == "PLANNED");
        items[1].GetProperty("type").GetString().ShouldBe("PROGRESS_PAYMENT");
        items[0].GetProperty("expectedDate").GetString().ShouldBe("2026-12-20");
        items[1].GetProperty("position").GetInt32().ShouldBe(0); // position = order of entry
        saved.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("event").GetString()).ShouldContain("PlanSaved");

        // The plan is edited as a whole: kept ids update, a new one is added, an absent one is removed.
        var peşinat = items[0].GetProperty("id").GetGuid();
        var hakedis = items[1].GetProperty("id").GetGuid();
        var second = await finance.SavedPlanAsync(
            job.Id,
            Item("Peşinat (güncel)", 150000m, "2026-12-22", id: peşinat),
            Item("Hakediş 1", 100000m, "2027-02-15", "PROGRESS_PAYMENT", hakedis),
            Item("Yeni kalem", 145000m, "2027-05-01"));

        var updated = second.GetProperty("planItems").EnumerateArray().ToList();
        updated.Select(i => i.GetProperty("name").GetString()).ShouldBe(["Peşinat (güncel)", "Hakediş 1", "Yeni kalem"]);
        updated[0].GetProperty("id").GetGuid().ShouldBe(peşinat);
        updated[1].GetProperty("id").GetGuid().ShouldBe(hakedis);
        updated.Select(i => i.GetProperty("id").GetGuid()).ShouldNotContain(items[2].GetProperty("id").GetGuid());
        second.GetProperty("planAmount").GetDecimal().ShouldBe(395000m);

        // The contract, customer and title are never touched by a plan save.
        second.GetProperty("contractAmount").GetDecimal().ShouldBe(395000m);
        second.GetProperty("title").GetString().ShouldBe(job.Title);
    }

    [Fact]
    public async Task AC4_InvoicedItem_CannotBeRemovedOrChangeAmount()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("plan-invoiced");
        var job = await factory.AddJobAsync(organization, 100000m);
        var (invoicedId, _) = await factory.AddInvoicedItemAsync(organization, job, "Faturalı", 60000m, Date(2026, 11, 1), "FT-1", Date(2026, 11, 1));
        var plannedId = await factory.AddPlanItemAsync(organization, job, "Planlı", 40000m, Date(2027, 1, 1));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // Removing the invoiced item, even with a balancing amount elsewhere: refused, naming the item.
        var removed = await owner.SavePlanAsync(job.Id, [Item("Planlı", 100000m, id: plannedId)]);
        removed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await removed.ReadJsonAsync()).GetProperty("detail").GetString()!.ShouldContain("Faturalı");

        // Changing its amount (the sum still equals the contract): refused.
        var changed = await owner.SavePlanAsync(job.Id, [Item("Faturalı", 70000m, "2026-11-01", id: invoicedId), Item("Planlı", 30000m, "2027-01-01", id: plannedId)]);
        changed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await changed.ReadJsonAsync()).GetProperty("detail").GetString()!.ShouldContain("tutarı değiştirilemez");

        var untouched = (await owner.GetJobAsync(job.Id)).GetProperty("planItems").EnumerateArray().ToList();
        untouched.Select(i => i.GetProperty("amount").GetDecimal()).ShouldBe([60000m, 40000m]);

        // Name, type and expected date still change; the planned item's amount may move with the sum intact.
        var ok = await owner.SavePlanAsync(job.Id, [Item("Peşinat (yeni ad)", 60000m, "2026-11-05", "PROGRESS_PAYMENT", invoicedId), Item("Planlı", 40000m, "2027-02-01", id: plannedId)]);
        ok.StatusCode.ShouldBe(HttpStatusCode.OK, await ok.Content.ReadAsStringAsync(Ct));
        var renamed = (await ok.ReadJsonAsync()).GetProperty("planItems")[0];
        renamed.GetProperty("name").GetString().ShouldBe("Peşinat (yeni ad)");
        renamed.GetProperty("type").GetString().ShouldBe("PROGRESS_PAYMENT");
        renamed.GetProperty("state").GetString().ShouldBe("INVOICED");
    }

    [Fact]
    public async Task AC4_ItemWithCancelledInvoice_CannotBeRemoved()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("plan-cancelled");
        var job = await factory.AddJobAsync(organization, 100000m);
        var itemId = await factory.AddPlanItemAsync(organization, job, "İptal fatura", 60000m, Date(2026, 11, 1));
        await factory.AddInvoiceAsync(organization, job, itemId, "FT-IPTAL", Date(2026, 11, 1), cancelled: true);
        var plannedId = await factory.AddPlanItemAsync(organization, job, "Planlı", 40000m, Date(2027, 1, 1));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var removed = await owner.SavePlanAsync(job.Id, [Item("Planlı", 100000m, id: plannedId)]);

        removed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await removed.ReadJsonAsync()).GetProperty("detail").GetString()!.ShouldContain("İptal fatura");

        // Without an active invoice its amount may change (the item is PLANNED again).
        var amended = await owner.SavePlanAsync(job.Id, [Item("İptal fatura", 50000m, "2026-11-01", id: itemId), Item("Planlı", 50000m, "2027-01-01", id: plannedId)]);
        amended.StatusCode.ShouldBe(HttpStatusCode.OK, await amended.Content.ReadAsStringAsync(Ct));
        var item = (await amended.ReadJsonAsync()).GetProperty("planItems")[0];
        item.GetProperty("state").GetString().ShouldBe("PLANNED");
        item.GetProperty("invoices")[0].GetProperty("cancelled").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Object);
    }

    [Fact]
    public async Task AC4_ForeignOrDuplicateItemIds_AreRefused()
    {
        factory.Clock.SetUtcNow(_now);
        var a = await factory.CreateOrganizationAsync("plan-ids-a");
        var b = await factory.CreateOrganizationAsync("plan-ids-b");
        var aJob = await factory.AddJobAsync(a, 1000m);
        var bJob = await factory.AddJobAsync(b, 1000m);
        var aItem = await factory.AddPlanItemAsync(a, aJob, "A", 1000m, Date(2027, 1, 1));
        var bItem = await factory.AddPlanItemAsync(b, bJob, "B", 1000m, Date(2027, 1, 1));
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);

        (await ownerA.SavePlanAsync(aJob.Id, [Item("B'nin kalemi", 1000m, id: bItem)])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ownerA.SavePlanAsync(aJob.Id, [Item("Bir", 500m, id: aItem), Item("Bir daha", 500m, id: aItem)])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ownerA.GetJobAsync(aJob.Id)).GetProperty("planItems")[0].GetProperty("name").GetString().ShouldBe("A");
    }
}

internal static class RawPutExtensions
{
    public static Task<HttpResponseMessage> PutRawAsync(this HttpClient client, string path, string json) =>
        client.PutAsync(path, new StringContent(json, System.Text.Encoding.UTF8, "application/json"), Ct);
}
