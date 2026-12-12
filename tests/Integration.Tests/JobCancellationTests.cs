using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-8 (spec 0009 requirement 12): a mistake is cancelled with a reason, never edited or deleted. The clock is 07.12.2026 12:00 in Istanbul.</summary>
[Trait("Category", "Integration")]
public class JobCancellationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    /// <summary>One item of the whole contract, invoiced 20.11 and collected in two parts (so the job is COMPLETED); ids of everything.</summary>
    private async Task<(HttpClient Finance, TestOrganization Organization, SeededJob Job, Guid ItemId, Guid InvoiceId, Guid FirstCollectionId, Guid SecondCollectionId)> CompletedJobAsync(string tag)
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync(tag);
        var job = await factory.AddJobAsync(organization, 10000m, "İptal edilecek iş");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await finance.PlannedItemAsync(job.Id, "Tek", 10000m);
        var invoiceId = (await finance.InvoiceAsync(job.Id, itemId, "FT-C1", "2026-11-20", 10000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Tek").GetProperty("id").GetGuid();
        await finance.CollectAsync(job.Id, invoiceId, "2026-11-25", 4000m).ExpectAsync(HttpStatusCode.Created);
        var done = await finance.CollectAsync(job.Id, invoiceId, "2026-12-01", 6000m).ExpectAsync(HttpStatusCode.Created);
        done.GetProperty("status").GetString().ShouldBe("COMPLETED");
        var collections = done.InvoiceOf("Tek").GetProperty("collections").EnumerateArray().ToList();
        return (finance, organization, job, itemId, invoiceId, collections[0].GetProperty("id").GetGuid(), collections[1].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task AC8_CancelCollection_ReopensRemaining_CompletedGoesActive()
    {
        var (finance, _, job, _, _, _, second) = await CompletedJobAsync("cancel-collection");

        var detail = await finance.CancelCollectionAsync(job.Id, second, "Yanlış tutar girildi").ExpectAsync(HttpStatusCode.OK);

        detail.GetProperty("status").GetString().ShouldBe("ACTIVE");
        detail.ItemNamed("Tek").GetProperty("state").GetString().ShouldBe("PARTIALLY_COLLECTED");
        detail.InvoiceOf("Tek").GetProperty("remainingAmount").GetRawText().ShouldBe("6000.00");
        detail.GetProperty("collectedAmount").GetRawText().ShouldBe("4000.00");
        detail.GetProperty("remainingAmount").GetRawText().ShouldBe("6000.00");
        (await finance.GetJobListAsync("status=closed")).IdsOf().ShouldNotContain(job.Id);
        (await finance.GetJobListAsync()).IdsOf().ShouldContain(job.Id);

        // The refused second cancellation of the same collection changes nothing.
        var again = await finance.CancelCollectionAsync(job.Id, second, "Tekrar");
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await again.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Bu tahsilat zaten iptal edilmiş.");
    }

    [Fact]
    public async Task AC8_CancelInvoice_RefusedWithActiveCollection()
    {
        var (finance, _, job, itemId, invoiceId, first, second) = await CompletedJobAsync("cancel-invoice");

        var refused = await finance.CancelInvoiceAsync(job.Id, invoiceId, "Hatalı fatura");

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Faturanın geçerli tahsilatı var; önce tahsilatları iptal edin.");
        (await finance.GetJobAsync(job.Id)).InvoiceOf("Tek").GetProperty("cancelled").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);

        await finance.CancelCollectionAsync(job.Id, first, "Yanlış").ExpectAsync(HttpStatusCode.OK);
        (await finance.CancelInvoiceAsync(job.Id, invoiceId, "Hatalı fatura")).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // one active collection left
        await finance.CancelCollectionAsync(job.Id, second, "Yanlış").ExpectAsync(HttpStatusCode.OK);

        var detail = await finance.CancelInvoiceAsync(job.Id, invoiceId, "Hatalı fatura").ExpectAsync(HttpStatusCode.OK);

        detail.ItemNamed("Tek").GetProperty("state").GetString().ShouldBe("PLANNED"); // the item returns to PLANLANDI
        detail.GetProperty("invoicedAmount").GetDecimal().ShouldBe(0m);

        // A new invoice may follow on the same item, with another number.
        var next = await finance.InvoiceAsync(job.Id, itemId, "FT-C2", "2026-12-02", 10000m).ExpectAsync(HttpStatusCode.Created);
        next.ItemNamed("Tek").GetProperty("state").GetString().ShouldBe("INVOICED");
        next.ItemNamed("Tek").GetProperty("invoices").GetArrayLength().ShouldBe(2);

        var gone = await finance.CancelInvoiceAsync(job.Id, invoiceId, "Tekrar");
        gone.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await gone.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Bu fatura zaten iptal edilmiş.");
    }

    [Fact]
    public async Task AC8_Cancelled_StaysVisibleWithWhoWhenWhy_ExcludedFromSums()
    {
        var (finance, organization, job, _, invoiceId, first, second) = await CompletedJobAsync("cancel-visible");
        factory.Clock.SetUtcNow(_now.AddHours(1));
        finance = await factory.SignedInAsync(organization.FinanceEmail); // an hour on: the first token has expired
        await finance.CancelCollectionAsync(job.Id, first, "  Yanlış hesaba  ").ExpectAsync(HttpStatusCode.OK);
        await finance.CancelCollectionAsync(job.Id, second, "Çek karşılıksız").ExpectAsync(HttpStatusCode.OK);
        var detail = await finance.CancelInvoiceAsync(job.Id, invoiceId, "Fatura hatalı").ExpectAsync(HttpStatusCode.OK);

        var invoice = detail.InvoiceOf("Tek");
        var cancelled = invoice.GetProperty("cancelled");
        cancelled.GetProperty("reason").GetString().ShouldBe("Fatura hatalı");
        cancelled.GetProperty("by").GetProperty("id").GetGuid().ShouldBe(await factory.UserIdAsync(organization.FinanceEmail));
        cancelled.GetProperty("by").GetProperty("fullName").GetString().ShouldStartWith("Finance");
        cancelled.GetProperty("at").GetDateTimeOffset().ShouldBe(_now.AddHours(1));

        var collections = invoice.GetProperty("collections").EnumerateArray().ToList();
        collections.Count.ShouldBe(2); // still listed, marked
        collections[0].GetProperty("cancelled").GetProperty("reason").GetString().ShouldBe("Yanlış hesaba"); // trimmed
        collections[1].GetProperty("cancelled").GetProperty("reason").GetString().ShouldBe("Çek karşılıksız");

        // Excluded from every sum, state and overdue check.
        invoice.GetProperty("collectedAmount").GetDecimal().ShouldBe(0m);
        invoice.GetProperty("remainingAmount").GetDecimal().ShouldBe(0m);
        invoice.GetProperty("isOverdue").GetBoolean().ShouldBeFalse();
        detail.GetProperty("invoicedAmount").GetDecimal().ShouldBe(0m);
        detail.GetProperty("collectedAmount").GetDecimal().ShouldBe(0m);
        detail.GetProperty("remainingAmount").GetRawText().ShouldBe("10000.00");
        var totals = (await finance.GetJobListAsync()).GetProperty("totals");
        totals.GetProperty("invoicedAmount").GetDecimal().ShouldBe(0m);
        totals.GetProperty("collectedAmount").GetDecimal().ShouldBe(0m);

        // The history names every cancellation.
        detail.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("event").GetString())
            .Count(e => e == "CollectionCancelled").ShouldBe(2);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AC8_CancelWithoutAReason_IsRefusedPerField(string? reason)
    {
        var (finance, _, job, _, invoiceId, first, _) = await CompletedJobAsync("cancel-reason");

        var collection = await finance.CancelCollectionAsync(job.Id, first, reason);
        var invoice = await finance.CancelInvoiceAsync(job.Id, invoiceId, reason);

        foreach (var response in new[] { collection, invoice })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.FieldErrorsAsync())["reason"].ShouldBe(["İptal gerekçesi gerekli."]);
        }

        var tooLong = await finance.CancelCollectionAsync(job.Id, first, new string('g', 201));
        (await tooLong.FieldErrorsAsync())["reason"].ShouldBe(["İptal gerekçesi en fazla 200 karakter olabilir."]);
        (await finance.CancelCollectionAsync(job.Id, first, new string('g', 200))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC8_CancelledInvoiceNumber_IsNotReused()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("cancel-number");
        var job = await factory.AddJobAsync(organization, 1000m);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await finance.PlannedItemAsync(job.Id, "Tek", 1000m);
        var invoiceId = (await finance.InvoiceAsync(job.Id, itemId, "FT-R", "2026-12-01", 1000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Tek").GetProperty("id").GetGuid();
        await finance.CancelInvoiceAsync(job.Id, invoiceId, "Yanlış").ExpectAsync(HttpStatusCode.OK);

        var reused = await finance.InvoiceAsync(job.Id, itemId, " ft-r ", "2026-12-02", 1000m);

        reused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await reused.FieldErrorsAsync())["number"].ShouldBe(["Bu fatura numarası kullanılmış."]);
        (await finance.GetJobAsync(job.Id)).ItemNamed("Tek").GetProperty("invoices").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task AC8_Database_RefusesEditAndDeleteOfFacts()
    {
        var (_, organization, job, _, invoiceId, first, _) = await CompletedJobAsync("cancel-database");

        foreach (var sql in new[]
        {
            $"UPDATE invoices SET amount = 1 WHERE id = '{invoiceId}'",
            $"UPDATE invoices SET number = 'DEGISTI' WHERE id = '{invoiceId}'",
            $"DELETE FROM invoices WHERE id = '{invoiceId}'",
            "TRUNCATE invoices CASCADE",
            $"UPDATE collections SET amount = 1 WHERE id = '{first}'",
            $"UPDATE collections SET collection_date = '2020-01-01' WHERE id = '{first}'",
            $"DELETE FROM collections WHERE id = '{first}'",
            "TRUNCATE collections",
        })
        {
            var error = await Should.ThrowAsync<PostgresException>(async () => await ExecuteAsync(sql));
            error.MessageText.ShouldContain("is not allowed", customMessage: sql);
        }

        // The one allowed change — the cancellation — cannot be repeated or rewritten once made.
        await ExecuteAsync($"UPDATE collections SET cancelled_at = now(), cancel_reason = 'x', cancelled_by_user_id = created_by_user_id WHERE id = '{first}'");
        var rewrite = await Should.ThrowAsync<PostgresException>(async () => await ExecuteAsync($"UPDATE collections SET cancel_reason = 'başka' WHERE id = '{first}'"));
        rewrite.MessageText.ShouldContain("is not allowed");

        var detail = await (await factory.SignedInAsync(organization.FinanceEmail)).GetJobAsync(job.Id);
        detail.InvoiceOf("Tek").GetProperty("amount").GetRawText().ShouldBe("10000.00");
        detail.InvoiceOf("Tek").GetProperty("number").GetString().ShouldBe("FT-C1");
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }
}
