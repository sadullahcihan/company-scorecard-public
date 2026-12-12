using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-9 (status and figures) and AC-11 (the list) on PostgreSQL, over jobs written straight into the database.</summary>
[Trait("Category", "Integration")]
public class JobListTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    // 7 Dec 2026, 12:00 in Istanbul.
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC9_StatusAndFigures_FollowRequirement10And13()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("figures");
        var jobs = await SeedFigureJobsAsync(organization);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var list = await owner.GetJobListAsync("status=all");

        JsonByNumber(list, jobs.NoPlan.Number).AssertFigures("ACTIVE", hasPlan: false, contract: 50000m, invoiced: 0m, collected: 0m, remaining: 50000m, overdue: 0m);
        JsonByNumber(list, jobs.Done.Number).AssertFigures("COMPLETED", hasPlan: true, contract: 100000m, invoiced: 100000m, collected: 100000m, remaining: 0m, overdue: 0m);
        JsonByNumber(list, jobs.Mixed.Number).AssertFigures("ACTIVE", hasPlan: true, contract: 200000m, invoiced: 200000m, collected: 40000m, remaining: 160000m, overdue: 60000m);
        JsonByNumber(list, jobs.PlannedOnly.Number).AssertFigures("ACTIVE", hasPlan: true, contract: 80000m, invoiced: 0m, collected: 0m, remaining: 80000m, overdue: 0m);
        JsonByNumber(list, jobs.Cancelled.Number).AssertFigures("ACTIVE", hasPlan: true, contract: 10000m, invoiced: 0m, collected: 0m, remaining: 10000m, overdue: 0m);

        // Open = ACTIVE (default), closed = COMPLETED.
        (await owner.GetJobListAsync()).NumbersOf().ShouldNotContain(jobs.Done.Number);
        (await owner.GetJobListAsync("status=open")).NumbersOf().Length.ShouldBe(4);
        (await owner.GetJobListAsync("status=closed")).NumbersOf().ShouldBe([jobs.Done.Number]);

        // The detail of the mixed job: item states, item sums and the overdue invoice with its days.
        var detail = await owner.GetJobAsync(jobs.Mixed.Id);
        var items = detail.GetProperty("planItems").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("state").GetString()).ShouldBe(["PARTIALLY_COLLECTED", "INVOICED"]);
        items[0].GetProperty("collectedAmount").GetDecimal().ShouldBe(40000m);
        items[0].GetProperty("remainingAmount").GetDecimal().ShouldBe(60000m);
        var overdueInvoice = items[0].GetProperty("invoices")[0];
        overdueInvoice.GetProperty("isOverdue").GetBoolean().ShouldBeTrue();
        overdueInvoice.GetProperty("overdueDays").GetInt32().ShouldBe(37); // due 31 Oct, today 7 Dec
        overdueInvoice.GetProperty("dueDate").GetString().ShouldBe("2026-10-31");
        overdueInvoice.GetProperty("collections").GetArrayLength().ShouldBe(1);
        items[1].GetProperty("invoices")[0].GetProperty("isOverdue").GetBoolean().ShouldBeFalse();

        // A planned item whose date has passed is "tarih geçti", never overdue; a cancelled invoice stays visible but counts nowhere.
        var planned = (await owner.GetJobAsync(jobs.PlannedOnly.Id)).GetProperty("planItems")[0];
        planned.GetProperty("state").GetString().ShouldBe("PLANNED");
        planned.GetProperty("isPastExpectedDate").GetBoolean().ShouldBeTrue();
        var cancelledItem = (await owner.GetJobAsync(jobs.Cancelled.Id)).GetProperty("planItems")[0];
        cancelledItem.GetProperty("state").GetString().ShouldBe("PLANNED");
        var cancelledInvoice = cancelledItem.GetProperty("invoices")[0];
        cancelledInvoice.GetProperty("cancelled").GetProperty("reason").GetString().ShouldBe("Hatalı fatura");
        cancelledInvoice.GetProperty("collectedAmount").GetDecimal().ShouldBe(0m);
        cancelledInvoice.GetProperty("collections")[0].GetProperty("cancelled").GetProperty("reason").GetString().ShouldBe("Yanlış tutar");
    }

    [Fact]
    public async Task AC9_ListFigures_EqualDetailFigures()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("same-figures");
        await SeedFigureJobsAsync(organization);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var list = await owner.GetJobListAsync("status=all");

        list.GetProperty("count").GetInt32().ShouldBe(5);
        foreach (var item in list.GetProperty("items").EnumerateArray())
        {
            var detail = await owner.GetJobAsync(item.GetProperty("id").GetGuid());
            foreach (var field in new[] { "contractAmount", "invoicedAmount", "collectedAmount", "remainingAmount", "overdueAmount" })
            {
                detail.GetProperty(field).GetDecimal().ShouldBe(item.GetProperty(field).GetDecimal(), $"{item.GetProperty("number").GetString()} {field}");
            }

            detail.GetProperty("hasOverdue").GetBoolean().ShouldBe(item.GetProperty("hasOverdue").GetBoolean());
            detail.GetProperty("hasPlan").GetBoolean().ShouldBe(item.GetProperty("hasPlan").GetBoolean());
            detail.GetProperty("status").GetString().ShouldBe(item.GetProperty("status").GetString());
        }

        // The four figures above the table are the sums of the rows.
        var totals = list.GetProperty("totals");
        var items = list.GetProperty("items").EnumerateArray().ToList();
        totals.GetProperty("contractAmount").GetDecimal().ShouldBe(items.Sum(i => i.GetProperty("contractAmount").GetDecimal()));
        totals.GetProperty("invoicedAmount").GetDecimal().ShouldBe(items.Sum(i => i.GetProperty("invoicedAmount").GetDecimal()));
        totals.GetProperty("collectedAmount").GetDecimal().ShouldBe(items.Sum(i => i.GetProperty("collectedAmount").GetDecimal()));
        totals.GetProperty("overdueAmount").GetDecimal().ShouldBe(items.Sum(i => i.GetProperty("overdueAmount").GetDecimal()));
    }

    [Fact]
    public async Task AC11_ShortSearchTerm_DoesNotMatchEveryJobNumber()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("ab");
        var first = await factory.AddJobAsync(organization, 10000m, "Köprü");
        var second = await factory.AddJobAsync(organization, 20000m, "Yol");
        var third = await factory.AddJobAsync(organization, 30000m, "Tünel");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // A bare "is" or "iş" is part of every stored number (IS-001) but names none of these jobs.
        foreach (var term in new[] { "is", "iş", "İŞ", "IS" })
        {
            (await owner.GetJobListAsync($"search={Uri.EscapeDataString(term)}")).GetProperty("count").GetInt32().ShouldBe(0, term);
        }

        // A number-like term still finds its job, however it is typed.
        (await owner.GetJobListAsync($"search={Uri.EscapeDataString(third.Number)}")).NumbersOf().ShouldBe([third.Number]);
        (await owner.GetJobListAsync($"search={Uri.EscapeDataString(third.Number.ToLowerInvariant())}")).NumbersOf().ShouldBe([third.Number]);
        (await owner.GetJobListAsync("search=İŞ-003")).NumbersOf().ShouldBe([third.Number]);
        (await owner.GetJobListAsync("search=003")).NumbersOf().ShouldBe([third.Number]);
        (await owner.GetJobListAsync("search=İŞ-")).GetProperty("count").GetInt32().ShouldBe(3);
        first.Number.ShouldBe("IS-001");
        second.Number.ShouldBe("IS-002");
    }

    [Fact]
    public async Task AC11_FiltersStatusResponsibleCollectionAndTurkishSearch()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("filters");
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var istanbul = await factory.AddJobAsync(organization, 10000m, "İSTANBUL metro hattı", responsibleId: salesId);
        var isik = await factory.AddJobAsync(organization, 20000m, "IŞIK fabrikası");
        var overdue = await factory.AddJobAsync(organization, 30000m, "Geciken iş");
        await factory.AddInvoicedItemAsync(organization, overdue, "Taksit 1", 30000m, Date(2026, 10, 1), "FT-2026/77", Date(2026, 10, 1));
        var done = await factory.AddJobAsync(organization, 40000m, "Biten iş", responsibleId: salesId);
        await factory.AddInvoicedItemAsync(organization, done, "Tek", 40000m, Date(2026, 10, 1), "FT-2026/78", Date(2026, 11, 20), 30, 40000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // Status: open is the default, closed = COMPLETED, all = both.
        (await owner.GetJobListAsync()).NumbersOf().ShouldNotContain(done.Number);
        (await owner.GetJobListAsync("status=closed")).NumbersOf().ShouldBe([done.Number]);
        (await owner.GetJobListAsync("status=all")).GetProperty("count").GetInt32().ShouldBe(4);

        // Responsible.
        (await owner.GetJobListAsync($"status=all&responsibleId={salesId}")).NumbersOf().Order(StringComparer.Ordinal)
            .ShouldBe(new[] { istanbul.Number, done.Number }.Order(StringComparer.Ordinal));

        // Collection: only jobs with an overdue invoice.
        (await owner.GetJobListAsync("collection=overdue")).NumbersOf().ShouldBe([overdue.Number]);
        (await owner.GetJobListAsync("collection=all")).GetProperty("count").GetInt32().ShouldBe(3);

        // Turkish search: İ/i and I/ı fold, title/number/customer/invoice number are searched, status filter still applies.
        (await owner.GetJobListAsync("search=istanbul")).NumbersOf().ShouldBe([istanbul.Number]);
        (await owner.GetJobListAsync("search=İSTANBUL")).NumbersOf().ShouldBe([istanbul.Number]);
        (await owner.GetJobListAsync("search=ışık")).NumbersOf().ShouldBe([isik.Number]);
        (await owner.GetJobListAsync("search=IŞIK")).NumbersOf().ShouldBe([isik.Number]);
        (await owner.GetJobListAsync("search=ft-2026/77")).NumbersOf().ShouldBe([overdue.Number]);
        (await owner.GetJobListAsync($"search={overdue.Number.ToLowerInvariant()}")).NumbersOf().ShouldBe([overdue.Number]);
        (await owner.GetJobListAsync("search=iş-003")).NumbersOf().ShouldBe([overdue.Number]);
        (await owner.GetJobListAsync("search=İŞ-003")).NumbersOf().ShouldBe([overdue.Number]);
        (await owner.GetJobListAsync("search=müşteri")).GetProperty("count").GetInt32().ShouldBe(3);
        (await owner.GetJobListAsync("search=ft-2026/78")).GetProperty("count").GetInt32().ShouldBe(0); // its job is closed
        (await owner.GetJobListAsync("status=all&search=ft-2026/78")).NumbersOf().ShouldBe([done.Number]);
        (await owner.GetJobListAsync("search=yok-böyle-bir-şey")).GetProperty("count").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC11_PagingFiftyLastChangedFirst()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("paging");
        var seeded = new List<SeededJob>();
        for (var i = 0; i < 55; i++)
        {
            seeded.Add(await factory.AddJobAsync(organization, 1000m + i, $"İş {i}", lastChangedAt: _now.AddMinutes(-60 + i)));
        }

        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var first = await owner.GetJobListAsync();
        var second = await owner.GetJobListAsync("pageIndex=1");

        first.GetProperty("size").GetInt32().ShouldBe(50);
        first.GetProperty("count").GetInt32().ShouldBe(55);
        first.GetProperty("pages").GetInt32().ShouldBe(2);
        first.GetProperty("index").GetInt32().ShouldBe(0);
        first.GetProperty("hasPrevious").GetBoolean().ShouldBeFalse();
        first.GetProperty("hasNext").GetBoolean().ShouldBeTrue();
        first.IdsOf().ShouldBe(seeded.AsEnumerable().Reverse().Take(50).Select(j => j.Id));
        second.GetProperty("hasPrevious").GetBoolean().ShouldBeTrue();
        second.GetProperty("hasNext").GetBoolean().ShouldBeFalse();
        second.IdsOf().ShouldBe(seeded.Take(5).Reverse().Select(j => j.Id));
    }

    [Fact]
    public async Task AC11_HeadingCountAndTotals_CoverAllMatches()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("totals");
        var oldest = new List<SeededJob>();
        for (var i = 0; i < 55; i++)
        {
            var job = await factory.AddJobAsync(organization, 1000m, $"Toplam {i}", lastChangedAt: _now.AddMinutes(-60 + i));
            if (i < 3)
            {
                oldest.Add(job); // on the second page
            }
        }

        // The three oldest jobs (page two) carry the invoiced, collected and overdue amounts.
        foreach (var job in oldest)
        {
            await factory.AddInvoicedItemAsync(organization, job, "Tek", 1000m, Date(2026, 10, 1), $"T-{job.Number}", Date(2026, 10, 1), 30, 250m);
        }

        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var list = await owner.GetJobListAsync();

        list.GetProperty("count").GetInt32().ShouldBe(55);
        list.GetProperty("items").GetArrayLength().ShouldBe(50);
        var totals = list.GetProperty("totals");
        totals.GetProperty("contractAmount").GetDecimal().ShouldBe(55000m);
        totals.GetProperty("invoicedAmount").GetDecimal().ShouldBe(3000m);
        totals.GetProperty("collectedAmount").GetDecimal().ShouldBe(750m);
        totals.GetProperty("overdueAmount").GetDecimal().ShouldBe(2250m);

        // The overdue filter's totals cover only the matching jobs.
        var overdue = await owner.GetJobListAsync("collection=overdue");
        overdue.GetProperty("count").GetInt32().ShouldBe(3);
        overdue.GetProperty("totals").GetProperty("contractAmount").GetDecimal().ShouldBe(3000m);
    }

    [Fact]
    public async Task CB8_OverdueJobCount_EqualsOverdueFilterRowCount()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("overdue-count");
        var jobs = await SeedFigureJobsAsync(organization); // Mixed has one overdue invoice
        var twoInvoices = await factory.AddJobAsync(organization, 90000m, "İki geciken fatura");
        await factory.AddInvoicedItemAsync(organization, twoInvoices, "Taksit 1", 30000m, Date(2026, 9, 1), "FT-O1", Date(2026, 9, 1));
        await factory.AddInvoicedItemAsync(organization, twoInvoices, "Taksit 2", 30000m, Date(2026, 10, 1), "FT-O2", Date(2026, 10, 1));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // A job counts once, however many of its invoices are overdue.
        var all = await owner.GetJobListAsync("status=all");
        all.GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(2);
        var overdue = await owner.GetJobListAsync("status=all&collection=overdue");
        overdue.GetProperty("count").GetInt32().ShouldBe(2);
        overdue.GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(overdue.GetProperty("count").GetInt32());

        // The count follows the same filters as the amount: a search narrows it, a job without an overdue invoice adds nothing.
        var searched = await owner.GetJobListAsync("status=all&search=Karışık");
        searched.GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(1);
        searched.GetProperty("totals").GetProperty("overdueAmount").GetDecimal().ShouldBe(60000m);
        var none = await owner.GetJobListAsync($"status=all&search={Uri.EscapeDataString("Plansız")}");
        none.GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(0);
        jobs.Mixed.Number.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task CB8_OverdueJobCount_Sales_CountsOnlyOwnJobs()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("overdue-sales");
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        var own = await factory.AddJobAsync(organization, 30000m, "Satışçının geciken işi", responsibleId: salesId);
        await factory.AddInvoicedItemAsync(organization, own, "Taksit 1", 30000m, Date(2026, 10, 1), "FT-S1", Date(2026, 10, 1));
        var other = await factory.AddJobAsync(organization, 40000m, "Başkasının geciken işi");
        await factory.AddInvoicedItemAsync(organization, other, "Taksit 1", 40000m, Date(2026, 10, 1), "FT-S2", Date(2026, 10, 1));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var sales = await factory.SignedInAsync(organization.SalesEmail);

        (await owner.GetJobListAsync("status=all")).GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(2);
        var salesList = await sales.GetJobListAsync("status=all");
        salesList.GetProperty("totals").GetProperty("overdueJobCount").GetInt32().ShouldBe(1);
        salesList.GetProperty("totals").GetProperty("overdueAmount").GetDecimal().ShouldBe(30000m);
    }

    private static System.Text.Json.JsonElement JsonByNumber(System.Text.Json.JsonElement list, string number) =>
        list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("number").GetString() == number);

    private async Task<FigureJobs> SeedFigureJobsAsync(TestOrganization organization)
    {
        var noPlan = await factory.AddJobAsync(organization, 50000m, "Plansız");

        var done = await factory.AddJobAsync(organization, 100000m, "Tamamlanan");
        await factory.AddInvoicedItemAsync(organization, done, "Peşinat", 60000m, Date(2026, 10, 1), "FT-D1", Date(2026, 10, 1), 30, 60000m);
        await factory.AddInvoicedItemAsync(organization, done, "Bakiye", 40000m, Date(2026, 11, 1), "FT-D2", Date(2026, 11, 1), 30, 25000m, 15000m);

        var mixed = await factory.AddJobAsync(organization, 200000m, "Karışık");
        await factory.AddInvoicedItemAsync(organization, mixed, "Taksit 1", 100000m, Date(2026, 10, 1), "FT-M1", Date(2026, 10, 1), 30, 40000m);
        await factory.AddInvoicedItemAsync(organization, mixed, "Taksit 2", 100000m, Date(2026, 12, 1), "FT-M2", Date(2026, 12, 1), 30);

        var plannedOnly = await factory.AddJobAsync(organization, 80000m, "Sadece plan");
        await factory.AddPlanItemAsync(organization, plannedOnly, "Taksit 1", 80000m, Date(2026, 11, 15));

        var cancelled = await factory.AddJobAsync(organization, 10000m, "İptal edilmiş fatura");
        var itemId = await factory.AddPlanItemAsync(organization, cancelled, "Tek", 10000m, Date(2026, 12, 20));
        var invoiceId = await factory.AddInvoiceAsync(organization, cancelled, itemId, "FT-C1", Date(2026, 11, 1), cancelled: true);
        await factory.AddCollectionAsync(organization, cancelled, invoiceId, Date(2026, 11, 2), 10000m, cancelled: true);

        return new FigureJobs(noPlan, done, mixed, plannedOnly, cancelled);
    }

    private sealed record FigureJobs(SeededJob NoPlan, SeededJob Done, SeededJob Mixed, SeededJob PlannedOnly, SeededJob Cancelled);
}

internal static class JobFigureAssertions
{
    public static void AssertFigures(this System.Text.Json.JsonElement item, string status, bool hasPlan, decimal contract, decimal invoiced, decimal collected, decimal remaining, decimal overdue)
    {
        var number = item.GetProperty("number").GetString();
        item.GetProperty("status").GetString().ShouldBe(status, number);
        item.GetProperty("hasPlan").GetBoolean().ShouldBe(hasPlan, number);
        item.GetProperty("contractAmount").GetDecimal().ShouldBe(contract, number);
        item.GetProperty("invoicedAmount").GetDecimal().ShouldBe(invoiced, number);
        item.GetProperty("collectedAmount").GetDecimal().ShouldBe(collected, number);
        item.GetProperty("remainingAmount").GetDecimal().ShouldBe(remaining, number);
        item.GetProperty("overdueAmount").GetDecimal().ShouldBe(overdue, number);
        item.GetProperty("hasOverdue").GetBoolean().ShouldBe(overdue > 0m, number);
    }
}
