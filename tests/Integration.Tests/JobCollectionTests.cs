using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-6 (spec 0009 requirement 7): partial collections, the remaining, and what is refused. The clock is 07.12.2026 12:00 in Istanbul.</summary>
[Trait("Category", "Integration")]
public class JobCollectionTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private TestOrganization? _organization; // per test: xunit builds one instance per test

    /// <summary>A job of one item of the whole contract, invoiced on 20.11.2026; returns the owner client, job and invoice ids.</summary>
    private async Task<(HttpClient Owner, SeededJob Job, Guid InvoiceId)> InvoicedJobAsync(string tag, decimal amount = 156000m)
    {
        factory.Clock.SetUtcNow(_now);
        var organization = _organization = await factory.CreateOrganizationAsync(tag);
        var job = await factory.AddJobAsync(organization, amount, "Tahsilatlı iş");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await finance.PlannedItemAsync(job.Id, "Tek", amount);
        var detail = await finance.InvoiceAsync(job.Id, itemId, "FT-1", "2026-11-20", amount).ExpectAsync(HttpStatusCode.Created);
        return (finance, job, detail.InvoiceOf("Tek").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task AC6_SeveralCollections_RemainingAndStates()
    {
        var (client, job, invoiceId) = await InvoicedJobAsync("collect-several");

        var first = await client.CollectAsync(job.Id, invoiceId, "2026-11-25", 50000m, "Avans").ExpectAsync(HttpStatusCode.Created);
        first.ItemNamed("Tek").GetProperty("state").GetString().ShouldBe("PARTIALLY_COLLECTED");
        first.InvoiceOf("Tek").GetProperty("remainingAmount").GetRawText().ShouldBe("106000.00");
        first.GetProperty("status").GetString().ShouldBe("ACTIVE");

        var second = await client.CollectAsync(job.Id, invoiceId, "2026-12-01", 56000.25m).ExpectAsync(HttpStatusCode.Created);
        second.InvoiceOf("Tek").GetProperty("collectedAmount").GetRawText().ShouldBe("106000.25");
        second.InvoiceOf("Tek").GetProperty("remainingAmount").GetRawText().ShouldBe("49999.75");
        second.ItemNamed("Tek").GetProperty("state").GetString().ShouldBe("PARTIALLY_COLLECTED");

        var third = await client.CollectAsync(job.Id, invoiceId, "2026-12-07", 49999.75m).ExpectAsync(HttpStatusCode.Created);
        third.ItemNamed("Tek").GetProperty("state").GetString().ShouldBe("COLLECTED");
        third.InvoiceOf("Tek").GetProperty("remainingAmount").GetDecimal().ShouldBe(0m);
        third.GetProperty("collectedAmount").GetRawText().ShouldBe("156000.00");
        third.GetProperty("remainingAmount").GetDecimal().ShouldBe(0m);
        third.GetProperty("status").GetString().ShouldBe("COMPLETED");

        var collections = third.InvoiceOf("Tek").GetProperty("collections").EnumerateArray().ToList();
        collections.Select(c => c.GetProperty("amount").GetRawText()).ShouldBe(["50000.00", "56000.25", "49999.75"]);
        collections[0].GetProperty("note").GetString().ShouldBe("Avans");
        collections[0].GetProperty("date").GetString().ShouldBe("2026-11-25");
        collections[0].GetProperty("createdBy").GetProperty("fullName").GetString().ShouldStartWith("Finance");
    }

    [Fact]
    public async Task AC6_OverpaymentRefused_NamesRemaining_200000Vs156000()
    {
        var (client, job, invoiceId) = await InvoicedJobAsync("collect-over");

        var response = await client.CollectAsync(job.Id, invoiceId, "2026-12-01", 200000m);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.FieldErrorsAsync())["amount"].ShouldBe(["Tahsilat tutarı kalan tutarı (₺156.000,00) aşıyor."]);
        (await client.GetJobAsync(job.Id)).InvoiceOf("Tek").GetProperty("collections").GetArrayLength().ShouldBe(0); // nothing saved

        await client.CollectAsync(job.Id, invoiceId, "2026-12-01", 100000m).ExpectAsync(HttpStatusCode.Created);
        var oneKurusOver = await client.CollectAsync(job.Id, invoiceId, "2026-12-02", 56000.01m);
        oneKurusOver.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await oneKurusOver.FieldErrorsAsync())["amount"].ShouldBe(["Tahsilat tutarı kalan tutarı (₺56.000,00) aşıyor."]);
        (await client.GetJobAsync(job.Id)).InvoiceOf("Tek").GetProperty("collections").GetArrayLength().ShouldBe(1);
    }

    public static TheoryData<string, string, string, string> InvalidCollections() => new()
    {
        { "amount zero", """{"date":"2026-12-01","amount":0}""", "amount", "Tutar sıfırdan büyük olmalı." },
        { "amount negative", """{"date":"2026-12-01","amount":-5}""", "amount", "Tutar sıfırdan büyük olmalı." },
        { "amount missing", """{"date":"2026-12-01"}""", "amount", "Tutar geçerli bir sayı olmalı." },
        { "amount three decimals", """{"date":"2026-12-01","amount":10.001}""", "amount", "Tutar en fazla iki ondalık basamak içerebilir." },
        { "date before the invoice date", """{"date":"2026-11-19","amount":100}""", "date", "Tahsilat tarihi fatura tarihinden önce olamaz." },
        { "date after today", """{"date":"2026-12-08","amount":100}""", "date", "Tahsilat tarihi bugünden sonra olamaz." },
        { "date missing", """{"amount":100}""", "date", "Tahsilat tarihi gerekli." },
        { "note 201 characters", $$"""{"date":"2026-12-01","amount":100,"note":"{{new string('n', 201)}}"}""", "note", "Not en fazla 200 karakter olabilir." },
    };

    [Theory]
    [MemberData(nameof(InvalidCollections))]
    public async Task AC6_InvalidCollection_RefusedNothingChanges(string caseName, string body, string property, string message)
    {
        var (client, job, invoiceId) = await InvoicedJobAsync("collect-invalid", 1000m);
        var version = await client.VersionOfAsync(job.Id);

        var response = await client.PostRawAsync($"/api/jobs/{job.Id}/invoices/{invoiceId}/collections", body.TrimEnd('}') + $",\"version\":{version}}}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, caseName);
        var errors = await response.FieldErrorsAsync();
        errors.ShouldContainKey(property, caseName);
        errors[property].ShouldContain(message, caseName);
        var after = await client.GetJobAsync(job.Id);
        after.GetProperty("version").GetUInt32().ShouldBe(version, caseName);
        after.InvoiceOf("Tek").GetProperty("collections").GetArrayLength().ShouldBe(0, caseName);
    }

    [Fact]
    public async Task AC6_CollectionOnTheInvoiceDateAndToday_AndNoteOf200_AreAccepted()
    {
        var (client, job, invoiceId) = await InvoicedJobAsync("collect-bounds", 1000m);

        await client.CollectAsync(job.Id, invoiceId, "2026-11-20", 100m, new string('n', 200)).ExpectAsync(HttpStatusCode.Created); // the invoice date itself
        await client.CollectAsync(job.Id, invoiceId, "2026-12-07", 900m).ExpectAsync(HttpStatusCode.Created); // today in Istanbul
    }

    [Fact]
    public async Task AC6_CollectionWithoutAValidInvoice_IsRefused()
    {
        var (client, job, invoiceId) = await InvoicedJobAsync("collect-no-invoice", 1000m);

        // An invoice that does not exist (or belongs to another job) is a 404; a cancelled one takes no collection (the item is planned again).
        await (await client.CollectAsync(job.Id, Guid.NewGuid(), "2026-12-01", 100m)).ShouldBeProblemAsync(HttpStatusCode.NotFound);
        var otherJob = await factory.AddJobAsync(_organization!, 500m, "Başka iş");
        await (await client.CollectAsync(otherJob.Id, invoiceId, "2026-12-01", 100m)).ShouldBeProblemAsync(HttpStatusCode.NotFound);

        await client.CancelInvoiceAsync(job.Id, invoiceId, "Yanlış fatura").ExpectAsync(HttpStatusCode.OK);
        var onCancelled = await client.CollectAsync(job.Id, invoiceId, "2026-12-01", 100m);
        onCancelled.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await onCancelled.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("İptal edilmiş faturaya tahsilat eklenemez.");
        (await client.GetJobAsync(job.Id)).GetProperty("collectedAmount").GetDecimal().ShouldBe(0m);
    }
}
