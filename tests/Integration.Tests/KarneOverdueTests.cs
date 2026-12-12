using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobMoneyClient;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-5 to AC-7 (spec 0015): Geciken tahsilat is today's state, by spec 0009 requirement 8, on local dates of Europe/Istanbul.</summary>
[Trait("Category", "Integration")]
public class KarneOverdueTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC5_WorkedExample_342000_3Invoices_3Jobs_40Days()
    {
        var example = await factory.SeedWorkedExampleAsync("od-ac5");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);

        var overdue = (await owner.GetKarneAsync("quarter")).OverdueOf();

        overdue.Money("amount").ShouldBe(342000m);
        overdue.GetProperty("invoiceCount").GetInt32().ShouldBe(3);
        overdue.GetProperty("jobCount").GetInt32().ShouldBe(3);
        overdue.GetProperty("oldestDays").GetInt32().ShouldBe(40);
        overdue.NoteOf().ShouldBeNull();
        overdue.GetProperty("scope").GetString().ShouldBe("ORGANIZATION");
    }

    [Fact]
    public async Task AC5_FT103_CountsFrom_09Dec_21_00Utc_With1Day()
    {
        var example = await factory.SeedWorkedExampleAsync("od-ac5b");

        // 23:59:59 Istanbul on the due date (09.12): FT-103 (72000) does not count.
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 9, 20, 59, 59, TimeSpan.Zero));
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);
        var before = (await owner.GetKarneAsync("quarter")).OverdueOf();
        before.Money("amount").ShouldBe(342000m);
        before.GetProperty("invoiceCount").GetInt32().ShouldBe(3);

        // One second later it is 10.12 00:00 in Istanbul: FT-103 counts, 1 day late; the oldest is a day older too.
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 9, 21, 0, 0, TimeSpan.Zero));
        var after = (await owner.GetKarneAsync("quarter")).OverdueOf();
        after.Money("amount").ShouldBe(414000m);
        after.GetProperty("invoiceCount").GetInt32().ShouldBe(4);
        after.GetProperty("oldestDays").GetInt32().ShouldBe(41);
    }

    [Fact]
    public async Task AC6_PartialCollection_Cancel_Remainder()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("od-ac6");
        var job = await factory.AddJobAsync(organization, 100000m);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await finance.PlannedItemAsync(job.Id, "Tek", 100000m, "2026-10-01");
        var invoiced = await finance.InvoiceAsync(job.Id, itemId, "FT-6", "2026-10-01", 100000m).ExpectAsync(HttpStatusCode.Created);
        var invoiceId = invoiced.InvoiceOf("Tek").GetProperty("id").GetGuid();
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.GetKarneAsync("quarter")).OverdueOf().Money("amount").ShouldBe(100000m);

        var version = await finance.VersionOfAsync(job.Id);
        var collected = await finance.CollectAsync(job.Id, invoiceId, "2026-12-01", 30000m, null, version).ExpectAsync(HttpStatusCode.Created);
        var overdue = (await owner.GetKarneAsync("quarter")).OverdueOf();
        overdue.Money("amount").ShouldBe(70000m);
        overdue.GetProperty("invoiceCount").GetInt32().ShouldBe(1);

        var collectionId = collected.InvoiceOf("Tek").GetProperty("collections").EnumerateArray().Single().GetProperty("id").GetGuid();
        version = await finance.VersionOfAsync(job.Id);
        await finance.CancelCollectionAsync(job.Id, collectionId, "Hata", version).ExpectAsync(HttpStatusCode.OK);
        (await owner.GetKarneAsync("quarter")).OverdueOf().Money("amount").ShouldBe(100000m);

        version = await finance.VersionOfAsync(job.Id);
        await finance.CollectAsync(job.Id, invoiceId, "2026-12-02", 100000m, null, version).ExpectAsync(HttpStatusCode.Created);
        var cleared = (await owner.GetKarneAsync("quarter")).OverdueOf();
        cleared.Money("amount").ShouldBe(0m);
        cleared.GetProperty("invoiceCount").GetInt32().ShouldBe(0);
        cleared.GetProperty("oldestDays").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        cleared.NoteOf().ShouldBe("NONE_OVERDUE");
    }

    [Fact]
    public async Task AC6_SameForMonthQuarterYear()
    {
        var example = await factory.SeedWorkedExampleAsync("od-ac6b");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);

        var raw = new List<string>();
        foreach (var period in new[] { "month", "quarter", "year" })
        {
            raw.Add((await owner.GetKarneAsync(period)).OverdueOf().GetRawText());
        }

        raw.Distinct().Count().ShouldBe(1);
    }

    [Fact]
    public async Task AC7_NothingOverdue_Zero_NoneOverdue()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("od-ac7a");
        var job = await factory.AddJobAsync(organization, 1000m);
        await factory.AddInvoiceWithCollectionsAsync(organization, job, "FT-7", 1000m, Date(2026, 12, 1), 30); // due 31.12
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var overdue = (await owner.GetKarneAsync("quarter")).OverdueOf();

        overdue.Money("amount").ShouldBe(0m);
        overdue.GetProperty("invoiceCount").GetInt32().ShouldBe(0);
        overdue.GetProperty("jobCount").GetInt32().ShouldBe(0);
        overdue.NoteOf().ShouldBe("NONE_OVERDUE");
    }

    [Fact]
    public async Task AC7_NoInvoice_NoInvoiceYet()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("od-ac7b");
        await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.GetKarneAsync("quarter")).OverdueOf().NoteOf().ShouldBe("NO_INVOICE_YET");

        // R2: an issued, then cancelled invoice is still "an invoice was issued".
        var job = await factory.AddJobAsync(organization, 2000m);
        await factory.AddInvoiceWithCollectionsAsync(organization, job, "FT-X", 2000m, Date(2026, 10, 1), 30, true);
        (await owner.GetKarneAsync("quarter")).OverdueOf().NoteOf().ShouldBe("NONE_OVERDUE");

        // Sales counts only its own jobs: it has no invoice of its own, so it still reads "NO_INVOICE_YET".
        var sales = await factory.SignedInAsync(organization.SalesEmail);
        (await sales.GetKarneAsync("quarter")).OverdueOf().NoteOf().ShouldBe("NO_INVOICE_YET");
    }
}
