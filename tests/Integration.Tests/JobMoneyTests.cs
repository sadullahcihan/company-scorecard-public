using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-10: money is exact decimal in every total — item, job and list — and the list's count and totals cover all pages.</summary>
[Trait("Category", "Integration")]
public class JobMoneyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC10_Sums_0_10_Plus_0_20_And_33333_33x3_And_Max_AreExact()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("exact");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // 0,10 + 0,20 = 0,30 in an item (two collections on one invoice), the job and the list.
        var tiny = await factory.AddJobAsync(organization, 0.30m, "Kuruş işi");
        await factory.AddInvoicedItemAsync(organization, tiny, "Birinci", 0.10m, Date(2026, 11, 1), "K-1", Date(2026, 11, 1), 30, 0.04m, 0.06m);
        await factory.AddInvoicedItemAsync(organization, tiny, "İkinci", 0.20m, Date(2026, 11, 2), "K-2", Date(2026, 11, 2), 30, 0.20m);

        // 33.333,33 × 3 against 100.000,00 leaves a kuruş.
        var thirds = await factory.AddJobAsync(organization, 100000.00m, "Üçe bölünen");
        for (var i = 1; i <= 3; i++)
        {
            await factory.AddInvoicedItemAsync(organization, thirds, $"Taksit {i}", 33333.33m, Date(2026, 11, i), $"U-{i}", Date(2026, 11, i), 30, 11111.11m);
        }

        // The largest amount, in two jobs: every sum stays exact to the kuruş.
        var maxOne = await factory.AddJobAsync(organization, 999999999.99m, "En büyük 1");
        await factory.AddInvoicedItemAsync(organization, maxOne, "Tek", 999999999.99m, Date(2026, 10, 1), "M-1", Date(2026, 10, 1), 30, 999999999.98m);
        var maxTwo = await factory.AddJobAsync(organization, 999999999.99m, "En büyük 2");
        await factory.AddInvoicedItemAsync(organization, maxTwo, "Tek", 999999999.99m, Date(2026, 10, 1), "M-2", Date(2026, 10, 1), 30, 0.01m);

        var tinyDetail = await owner.GetJobAsync(tiny.Id);
        tinyDetail.GetProperty("collectedAmount").GetDecimal().ShouldBe(0.30m);
        tinyDetail.GetProperty("invoicedAmount").GetDecimal().ShouldBe(0.30m);
        tinyDetail.GetProperty("remainingAmount").GetDecimal().ShouldBe(0.00m);
        tinyDetail.GetProperty("status").GetString().ShouldBe("COMPLETED");
        var firstItem = tinyDetail.GetProperty("planItems")[0];
        firstItem.GetProperty("collectedAmount").GetDecimal().ShouldBe(0.10m);
        firstItem.GetProperty("state").GetString().ShouldBe("COLLECTED");

        var thirdsDetail = await owner.GetJobAsync(thirds.Id);
        thirdsDetail.GetProperty("planAmount").GetDecimal().ShouldBe(99999.99m);
        thirdsDetail.GetProperty("planDifference").GetDecimal().ShouldBe(0.01m);
        thirdsDetail.GetProperty("invoicedAmount").GetDecimal().ShouldBe(99999.99m);
        thirdsDetail.GetProperty("collectedAmount").GetDecimal().ShouldBe(33333.33m);
        thirdsDetail.GetProperty("remainingAmount").GetDecimal().ShouldBe(66666.67m);

        var maxDetail = await owner.GetJobAsync(maxOne.Id);
        maxDetail.GetProperty("collectedAmount").GetDecimal().ShouldBe(999999999.98m);
        maxDetail.GetProperty("remainingAmount").GetDecimal().ShouldBe(0.01m);

        var list = await owner.GetJobListAsync("status=all");
        var byTitle = list.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("title").GetString()!);
        byTitle["Kuruş işi"].GetProperty("collectedAmount").GetDecimal().ShouldBe(0.30m);
        byTitle["Üçe bölünen"].GetProperty("invoicedAmount").GetDecimal().ShouldBe(99999.99m);
        byTitle["Üçe bölünen"].GetProperty("collectedAmount").GetDecimal().ShouldBe(33333.33m);

        var totals = list.GetProperty("totals");
        totals.GetProperty("contractAmount").GetDecimal().ShouldBe(0.30m + 100000.00m + 999999999.99m + 999999999.99m);
        totals.GetProperty("invoicedAmount").GetDecimal().ShouldBe(0.30m + 99999.99m + 999999999.99m + 999999999.99m);
        totals.GetProperty("collectedAmount").GetDecimal().ShouldBe(0.30m + 33333.33m + 999999999.98m + 0.01m);
        totals.GetProperty("overdueAmount").GetDecimal().ShouldBe(0.00m + 66666.66m + 0.01m + 999999999.98m);
    }

    [Fact]
    public async Task AC10_ListTotalAndCount_CoverAllPages()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("pages");
        for (var i = 0; i < 53; i++)
        {
            await factory.AddJobAsync(organization, 0.10m, $"Küçük {i}", lastChangedAt: _now.AddMinutes(-i));
        }

        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var list = await owner.GetJobListAsync();

        list.GetProperty("items").GetArrayLength().ShouldBe(50);
        list.GetProperty("count").GetInt32().ShouldBe(53);
        list.GetProperty("totals").GetProperty("contractAmount").GetDecimal().ShouldBe(5.30m); // 53 × 0,10, not 5 × and not the page's 5,00
    }

    [Fact]
    public async Task AC10_ListTotals_TenKurusPlusTwentyKurus_AreExactlyThirtyKurus()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("kurus-totals");
        var first = await factory.AddJobAsync(organization, 1.00m, "Bir");
        await factory.AddInvoicedItemAsync(organization, first, "Kalem", 1.00m, Date(2026, 11, 1), "KT-1", Date(2026, 11, 1), 30, 0.10m);
        var second = await factory.AddJobAsync(organization, 1.00m, "İki");
        await factory.AddInvoicedItemAsync(organization, second, "Kalem", 1.00m, Date(2026, 11, 1), "KT-2", Date(2026, 11, 1), 30, 0.20m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var totals = (await owner.GetJobListAsync()).GetProperty("totals");

        // The raw JSON text must be 0.3, not 0.30000000000000004 (a double sum): compare the text, not a parsed decimal.
        totals.GetProperty("collectedAmount").GetRawText().ShouldBe("0.30");
    }

    [Fact]
    public async Task AC10_CollectionsThroughTheApi_TenKurusPlusTwentyKurus_AreExactlyThirtyKurus()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("kurus-api");
        var job = await factory.AddJobAsync(organization, 1.00m, "Kuruş");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await finance.PlannedItemAsync(job.Id, "Kalem", 1.00m);
        var invoiceId = (await finance.InvoiceAsync(job.Id, itemId, "KA-1", "2026-12-01", 1.00m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Kalem").GetProperty("id").GetGuid();
        await finance.CollectAsync(job.Id, invoiceId, "2026-12-02", 0.10m).ExpectAsync(HttpStatusCode.Created);

        var detail = await finance.CollectAsync(job.Id, invoiceId, "2026-12-02", 0.20m).ExpectAsync(HttpStatusCode.Created);

        // Exact JSON text: a double sum would print 0.30000000000000004.
        detail.GetProperty("collectedAmount").GetRawText().ShouldBe("0.30");
        detail.InvoiceOf("Kalem").GetProperty("collectedAmount").GetRawText().ShouldBe("0.30");
        detail.ItemNamed("Kalem").GetProperty("collectedAmount").GetRawText().ShouldBe("0.30");
        detail.InvoiceOf("Kalem").GetProperty("remainingAmount").GetRawText().ShouldBe("0.70");
        (await finance.GetJobListAsync()).GetProperty("totals").GetProperty("collectedAmount").GetRawText().ShouldBe("0.30");
    }

    [Fact]
    public async Task AC10_ThreeThirdsOfAHundredThousand_AndTheMaximum_AreExactThroughTheApi()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("thirds-api");
        var job = await factory.AddJobAsync(organization, 100000.00m, "Üçte bir");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var plan = await finance.SavedPlanAsync(job.Id, Item("Bir", 33333.33m, "2026-12-01"), Item("İki", 33333.33m, "2026-12-02"), Item("Üç", 33333.34m, "2026-12-03"));
        foreach (var (name, amount) in new[] { ("Bir", 33333.33m), ("İki", 33333.33m), ("Üç", 33333.34m) })
        {
            var itemId = plan.ItemNamed(name).GetProperty("id").GetGuid();
            var invoiced = await finance.InvoiceAsync(job.Id, itemId, "FT-" + name, "2026-12-04", amount).ExpectAsync(HttpStatusCode.Created);
            await finance.CollectAsync(job.Id, invoiced.InvoiceOf(name).GetProperty("id").GetGuid(), "2026-12-05", amount).ExpectAsync(HttpStatusCode.Created);
        }

        var detail = await finance.GetJobAsync(job.Id);

        detail.GetProperty("invoicedAmount").GetRawText().ShouldBe("100000.00");
        detail.GetProperty("collectedAmount").GetRawText().ShouldBe("100000.00");
        detail.GetProperty("status").GetString().ShouldBe("COMPLETED");

        // The largest amount accepted, invoiced and collected in full, keeps its kuruş.
        var big = await factory.AddJobAsync(organization, 999999999.99m, "En büyük");
        var bigItem = await finance.PlannedItemAsync(big.Id, "Tek", 999999999.99m);
        var bigInvoice = (await finance.InvoiceAsync(big.Id, bigItem, "FT-BIG", "2026-12-04", 999999999.99m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Tek").GetProperty("id").GetGuid();
        var bigDetail = await finance.CollectAsync(big.Id, bigInvoice, "2026-12-05", 999999999.99m).ExpectAsync(HttpStatusCode.Created);
        bigDetail.GetProperty("collectedAmount").GetRawText().ShouldBe("999999999.99");
    }
}
