using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-5 (spec 0009 requirement 6): an invoice on a planned item, refused per field. The clock is 07.12.2026 12:00 in Istanbul.</summary>
[Trait("Category", "Integration")]
public class JobInvoiceTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AC5_Invoice_SetsInvoicedWithItemAmount()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("invoice-ok");
        var job = await factory.AddJobAsync(organization, 256000m, "Faturalı iş");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var plan = await finance.SavedPlanAsync(job.Id, Item("Taksit 1", 100000m, "2026-11-01"), Item("Taksit 2", 156000m, "2026-12-01"));
        var itemId = plan.ItemNamed("Taksit 2").GetProperty("id").GetGuid();

        var response = await finance.InvoiceAsync(job.Id, itemId, "  FT-12  ", "2026-12-05", 156000m);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var detail = await response.ReadJsonAsync();
        var item = detail.ItemNamed("Taksit 2");
        item.GetProperty("state").GetString().ShouldBe("INVOICED");
        item.GetProperty("amount").GetRawText().ShouldBe("156000.00"); // recording an invoice does not change the plan
        var invoice = item.GetProperty("invoices").EnumerateArray().ShouldHaveSingleItem();
        invoice.GetProperty("number").GetString().ShouldBe("FT-12"); // trimmed
        invoice.GetProperty("invoiceDate").GetString().ShouldBe("2026-12-05");
        invoice.GetProperty("amount").GetRawText().ShouldBe("156000.00");
        invoice.GetProperty("paymentTermDays").GetInt32().ShouldBe(30);
        invoice.GetProperty("dueDate").GetString().ShouldBe("2027-01-04");
        invoice.GetProperty("remainingAmount").GetRawText().ShouldBe("156000.00");
        invoice.GetProperty("createdBy").GetProperty("id").GetGuid().ShouldBe(await factory.UserIdAsync(organization.FinanceEmail));
        detail.ItemNamed("Taksit 1").GetProperty("state").GetString().ShouldBe("PLANNED");
        detail.GetProperty("invoicedAmount").GetRawText().ShouldBe("156000.00");
        detail.GetProperty("status").GetString().ShouldBe("ACTIVE");

        // The write moved the job (a new version) and the answer is the refreshed detail.
        detail.GetProperty("version").GetUInt32().ShouldNotBe(plan.GetProperty("version").GetUInt32());
        (await finance.GetJobAsync(job.Id)).GetProperty("invoicedAmount").GetRawText().ShouldBe("156000.00");
    }

    [Fact]
    public async Task AC5_InvoiceDate_IsTodayInIstanbul_NotInUtc()
    {
        // 21:30 UTC on 07.12 is already 08.12 00:30 in Istanbul: tomorrow in UTC is today there.
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 7, 21, 30, 0, TimeSpan.Zero));
        var organization = await factory.CreateOrganizationAsync("invoice-zone");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var itemId = await owner.PlannedItemAsync(job.Id, "Tek", 1000m);

        (await owner.InvoiceAsync(job.Id, itemId, "FT-Z2", "2026-12-09", 1000m)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.InvoiceAsync(job.Id, itemId, "FT-Z1", "2026-12-08", 1000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    public static TheoryData<string, string, string?, string> InvalidInvoices() => new()
    {
        { "number empty", """{"number":"","invoiceDate":"2026-12-05","amount":1000}""", "number", "Fatura numarası gerekli." },
        { "number blank", """{"number":"   ","invoiceDate":"2026-12-05","amount":1000}""", "number", "Fatura numarası gerekli." },
        { "number missing", """{"invoiceDate":"2026-12-05","amount":1000}""", "number", "Fatura numarası gerekli." },
        { "number 41 characters", $$"""{"number":"{{new string('F', 41)}}","invoiceDate":"2026-12-05","amount":1000}""", "number", "Fatura numarası en fazla 40 karakter olabilir." },
        { "number used in other case and spaces", """{"number":"  ft-1 ","invoiceDate":"2026-12-05","amount":1000}""", "number", "Bu fatura numarası kullanılmış." },
        { "number used, Turkish İ", """{"number":"inv-1","invoiceDate":"2026-12-05","amount":1000}""", "number", "Bu fatura numarası kullanılmış." },
        { "date missing", """{"number":"FT-9","amount":1000}""", "invoiceDate", "Fatura tarihi gerekli." },
        { "date after today in Istanbul", """{"number":"FT-9","invoiceDate":"2026-12-08","amount":1000}""", "invoiceDate", "Fatura tarihi bugünden sonra olamaz." },
        { "amount different from the item", """{"number":"FT-9","invoiceDate":"2026-12-05","amount":999.99}""", "amount", "Fatura tutarı plan kaleminin tutarına (₺1.000,00) eşit olmalı." },
        { "amount missing", """{"number":"FT-9","invoiceDate":"2026-12-05"}""", "amount", "Tutar geçerli bir sayı olmalı." },
        { "amount zero", """{"number":"FT-9","invoiceDate":"2026-12-05","amount":0}""", "amount", "Tutar sıfırdan büyük olmalı." },
        { "amount three decimals", """{"number":"FT-9","invoiceDate":"2026-12-05","amount":1000.001}""", "amount", "Tutar en fazla iki ondalık basamak içerebilir." },
        { "version missing", """{"number":"FT-9","invoiceDate":"2026-12-05","amount":1000,"version":null}""", "version", "Sürüm bilgisi gerekli." },
        { "second active invoice on the item", """{"number":"FT-9","invoiceDate":"2026-12-05","amount":1000}""", null, "“Tek” kaleminin geçerli bir faturası var." },
    };

    [Theory]
    [MemberData(nameof(InvalidInvoices))]
    public async Task AC5_InvalidInvoice_RefusedPerField(string caseName, string body, string? property, string message)
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("invoice-invalid");
        var job = await factory.AddJobAsync(organization, 3000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var plan = await owner.SavedPlanAsync(job.Id, Item("Tek", 1000m), Item("Diğer", 1000m), Item("Üçüncü", 1000m));
        var itemId = plan.ItemNamed("Tek").GetProperty("id").GetGuid();
        var otherId = plan.ItemNamed("Diğer").GetProperty("id").GetGuid();
        var thirdId = plan.ItemNamed("Üçüncü").GetProperty("id").GetGuid();
        (await owner.InvoiceAsync(job.Id, otherId, "FT-1", "2026-12-01", 1000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await owner.InvoiceAsync(job.Id, thirdId, "İNV-1", "2026-12-01", 1000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var secondActive = property is null;
        if (secondActive)
        {
            (await owner.InvoiceAsync(job.Id, itemId, "FT-FIRST", "2026-12-02", 1000m)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var version = await owner.VersionOfAsync(job.Id);
        var withVersion = body.Contains("\"version\"", StringComparison.Ordinal) ? body : body.TrimEnd('}') + $",\"version\":{version}}}";
        var response = await owner.PostRawAsync($"/api/jobs/{job.Id}/plan-items/{itemId}/invoice", withVersion);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, caseName);
        if (property is null)
        {
            (await response.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(message, caseName);
        }
        else
        {
            var errors = await response.FieldErrorsAsync();
            errors.ShouldContainKey(property, caseName);
            errors[property].ShouldContain(message, caseName);
        }

        // Nothing changed: the same version, no new invoice on the item (the one second-invoice case keeps its first).
        var after = await owner.GetJobAsync(job.Id);
        after.GetProperty("version").GetUInt32().ShouldBe(version, caseName);
        after.ItemNamed("Tek").GetProperty("invoices").GetArrayLength().ShouldBe(secondActive ? 1 : 0, caseName);
    }

    [Fact]
    public async Task AC5_InvoiceOnAnItemOfAnotherJob_Is404()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("invoice-wrong-job");
        var first = await factory.AddJobAsync(organization, 1000m, "Birinci");
        var second = await factory.AddJobAsync(organization, 1000m, "İkinci");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var itemOfFirst = await owner.PlannedItemAsync(first.Id, "Tek", 1000m);

        var response = await owner.InvoiceAsync(second.Id, itemOfFirst, "FT-X", "2026-12-05", 1000m);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound);
        (await owner.GetJobAsync(first.Id)).GetProperty("invoicedAmount").GetDecimal().ShouldBe(0m);
    }
}
