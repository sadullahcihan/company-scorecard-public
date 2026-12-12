using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobPlanClient;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-7 (spec 0009 requirement 8): due date and overdue on local dates of Europe/Istanbul, with a fixed clock.</summary>
[Trait("Category", "Integration")]
public class JobOverdueTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static DateTimeOffset Utc(int month, int day, int hour, int minute = 0, int second = 0) => new(2026, month, day, hour, minute, second, TimeSpan.Zero);

    [Fact]
    public async Task AC7_InvoiceOf28Oct30Days_NotOverdueOn27Nov_Overdue1DayOn28NovAtIstanbulMidnight()
    {
        factory.Clock.SetUtcNow(Utc(10, 28, 9));
        var organization = await factory.CreateOrganizationAsync("overdue-boundary");
        var job = await factory.AddJobAsync(organization, 100000m);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await finance.PlannedItemAsync(job.Id, "Tek", 100000m, "2026-10-28");
        var invoiced = await finance.InvoiceAsync(job.Id, itemId, "FT-28", "2026-10-28", 100000m).ExpectAsync(HttpStatusCode.Created);
        invoiced.InvoiceOf("Tek").GetProperty("dueDate").GetString().ShouldBe("2026-11-27");

        // 27.11 23:59:59 in Istanbul (UTC+3) — the due date itself: not overdue.
        factory.Clock.SetUtcNow(Utc(11, 27, 20, 59, 59));
        finance = await factory.SignedInAsync(organization.FinanceEmail); // a month on: the first token has expired
        var onDueDate = await finance.GetJobAsync(job.Id);
        onDueDate.InvoiceOf("Tek").GetProperty("isOverdue").GetBoolean().ShouldBeFalse();
        onDueDate.GetProperty("hasOverdue").GetBoolean().ShouldBeFalse();
        onDueDate.GetProperty("overdueAmount").GetDecimal().ShouldBe(0m);
        (await finance.GetJobListAsync("collection=overdue")).IdsOf().ShouldNotContain(job.Id);

        // One second later it is 28.11 00:00:00 in Istanbul: day 1.
        factory.Clock.SetUtcNow(Utc(11, 27, 21, 0, 0));
        var overdue = await finance.GetJobAsync(job.Id);
        var invoice = overdue.InvoiceOf("Tek");
        invoice.GetProperty("isOverdue").GetBoolean().ShouldBeTrue();
        invoice.GetProperty("overdueDays").GetInt32().ShouldBe(1);
        overdue.GetProperty("hasOverdue").GetBoolean().ShouldBeTrue();
        overdue.GetProperty("overdueAmount").GetRawText().ShouldBe("100000.00");
        (await finance.GetJobListAsync("collection=overdue")).IdsOf().ShouldContain(job.Id);
    }

    [Fact]
    public async Task AC7_PartlyCollected_StaysOverdue_FullyCollected_Stops()
    {
        factory.Clock.SetUtcNow(Utc(11, 10, 9));
        var organization = await factory.CreateOrganizationAsync("overdue-partial");
        var job = await factory.AddJobAsync(organization, 100000m);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var itemId = await finance.PlannedItemAsync(job.Id, "Tek", 100000m, "2026-10-01");
        var invoiceId = (await finance.InvoiceAsync(job.Id, itemId, "FT-P", "2026-10-01", 100000m).ExpectAsync(HttpStatusCode.Created)).InvoiceOf("Tek").GetProperty("id").GetGuid();

        var partly = await finance.CollectAsync(job.Id, invoiceId, "2026-11-05", 40000m).ExpectAsync(HttpStatusCode.Created);

        partly.InvoiceOf("Tek").GetProperty("isOverdue").GetBoolean().ShouldBeTrue();
        partly.InvoiceOf("Tek").GetProperty("overdueDays").GetInt32().ShouldBe(10); // due 31.10, today 10.11
        partly.GetProperty("overdueAmount").GetRawText().ShouldBe("60000.00"); // the remaining, not the invoice
        (await finance.GetJobListAsync("collection=overdue")).GetProperty("totals").GetProperty("overdueAmount").GetRawText().ShouldBe("60000.00");

        var done = await finance.CollectAsync(job.Id, invoiceId, "2026-11-10", 60000m).ExpectAsync(HttpStatusCode.Created);

        done.InvoiceOf("Tek").GetProperty("isOverdue").GetBoolean().ShouldBeFalse();
        done.InvoiceOf("Tek").GetProperty("overdueDays").GetInt32().ShouldBe(0);
        done.GetProperty("hasOverdue").GetBoolean().ShouldBeFalse();
        done.GetProperty("overdueAmount").GetDecimal().ShouldBe(0m);
        (await finance.GetJobListAsync("collection=overdue")).IdsOf().ShouldNotContain(job.Id);
    }

    [Fact]
    public async Task AC7_TermChange_AppliesOnlyToLaterInvoices()
    {
        factory.Clock.SetUtcNow(Utc(12, 1, 9));
        var organization = await factory.CreateOrganizationAsync("overdue-term");
        var job = await factory.AddJobAsync(organization, 2000m);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var plan = await finance.SavedPlanAsync(job.Id, Item("A", 1000m, "2026-12-01"), Item("B", 1000m, "2026-12-15"));
        await finance.InvoiceAsync(job.Id, plan.ItemNamed("A").GetProperty("id").GetGuid(), "FT-A", "2026-12-01", 1000m).ExpectAsync(HttpStatusCode.Created);

        var changed = await finance.ChangeTermAsync(job.Id, 45).ExpectAsync(HttpStatusCode.OK);

        changed.GetProperty("paymentTermDays").GetInt32().ShouldBe(45);
        changed.InvoiceOf("A").GetProperty("dueDate").GetString().ShouldBe("2026-12-31"); // still 30 days
        changed.InvoiceOf("A").GetProperty("paymentTermDays").GetInt32().ShouldBe(30);

        var later = await finance.InvoiceAsync(job.Id, plan.ItemNamed("B").GetProperty("id").GetGuid(), "FT-B", "2026-12-01", 1000m).ExpectAsync(HttpStatusCode.Created);
        later.InvoiceOf("B").GetProperty("paymentTermDays").GetInt32().ShouldBe(45);
        later.InvoiceOf("B").GetProperty("dueDate").GetString().ShouldBe("2027-01-15");
        later.InvoiceOf("A").GetProperty("dueDate").GetString().ShouldBe("2026-12-31");

        // The term moves the job (it is a change, so the list orders by it) and is on the history.
        later.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("event").GetString()).ShouldContain("PaymentTermChanged");
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(365, true)]
    [InlineData(-1, false)]
    [InlineData(366, false)]
    public async Task AC7_TermIsAWholeNumberFrom0To365(int days, bool accepted)
    {
        factory.Clock.SetUtcNow(Utc(12, 1, 9));
        var organization = await factory.CreateOrganizationAsync("overdue-term-range");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.ChangeTermAsync(job.Id, days);

        if (accepted)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
            (await owner.GetJobAsync(job.Id)).GetProperty("paymentTermDays").GetInt32().ShouldBe(days);
        }
        else
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.FieldErrorsAsync())["days"].ShouldBe(["Vade günü 0 ile 365 arasında olmalı."]);
            (await owner.GetJobAsync(job.Id)).GetProperty("paymentTermDays").GetInt32().ShouldBe(30);
        }
    }

    [Fact]
    public async Task AC7_ZeroDayTerm_IsOverdueTheDayAfterTheInvoiceDate()
    {
        factory.Clock.SetUtcNow(Utc(12, 1, 9));
        var organization = await factory.CreateOrganizationAsync("overdue-zero");
        var job = await factory.AddJobAsync(organization, 1000m);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        await owner.ChangeTermAsync(job.Id, 0).ExpectAsync(HttpStatusCode.OK);
        var itemId = await owner.PlannedItemAsync(job.Id, "Tek", 1000m);
        var detail = await owner.InvoiceAsync(job.Id, itemId, "FT-0", "2026-12-01", 1000m).ExpectAsync(HttpStatusCode.Created);

        detail.InvoiceOf("Tek").GetProperty("dueDate").GetString().ShouldBe("2026-12-01");
        detail.InvoiceOf("Tek").GetProperty("isOverdue").GetBoolean().ShouldBeFalse(); // due today

        factory.Clock.SetUtcNow(Utc(12, 2, 9));
        owner = await factory.SignedInAsync(organization.OwnerEmail);
        var next = await owner.GetJobAsync(job.Id);
        next.InvoiceOf("Tek").GetProperty("overdueDays").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC7_UnissuedPastDateItem_IsNeverOverdue()
    {
        factory.Clock.SetUtcNow(Utc(12, 7, 9));
        var organization = await factory.CreateOrganizationAsync("overdue-unissued");
        var job = await factory.AddJobAsync(organization, 1000m);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        await finance.PlannedItemAsync(job.Id, "Eski tarihli", 1000m, "2026-01-01");

        var detail = await finance.GetJobAsync(job.Id);

        var item = detail.ItemNamed("Eski tarihli");
        item.GetProperty("state").GetString().ShouldBe("PLANNED");
        item.GetProperty("isPastExpectedDate").GetBoolean().ShouldBeTrue(); // the neutral "tarih geçti" tag
        detail.GetProperty("hasOverdue").GetBoolean().ShouldBeFalse();
        detail.GetProperty("overdueAmount").GetDecimal().ShouldBe(0m);
        (await finance.GetJobListAsync("collection=overdue")).IdsOf().ShouldNotContain(job.Id);
    }
}
