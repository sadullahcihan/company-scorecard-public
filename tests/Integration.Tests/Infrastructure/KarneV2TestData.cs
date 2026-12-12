using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>The AC-1/2/5 worked example (spec 0015) as ids; the figures are in <see cref="KarneV2TestData"/>.</summary>
public sealed record KarneV2Example(
    TestOrganization Organization,
    Guid SalesId,
    SeededJob Job2,
    SeededJob Job3,
    SeededJob Job4,
    Guid ToPayExpenseId);

/// <summary>Seed and read helpers of the Karne v2 tests. Kept apart from ApiClientExtensions.cs on purpose (plan 0015, Files).</summary>
public static class KarneV2TestData
{
    /// <summary>Wednesday 9 Dec 2026 12:00 in Istanbul: "today" of the worked example; Bu çeyrek = 01.10.2026–31.12.2026.</summary>
    public static DateTimeOffset Today { get; } = new(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A plan item plus its invoice (amount = the item's) and optional active collections, all dated by the caller.</summary>
    public static async Task<Guid> AddInvoiceWithCollectionsAsync(
        this ScorecardApiFactory factory,
        TestOrganization organization,
        SeededJob job,
        string number,
        decimal amount,
        DateOnly invoiceDate,
        int termDays,
        bool cancelled = false,
        params (DateOnly Date, decimal Amount, bool Cancelled)[] collections)
    {
        var itemId = await factory.AddPlanItemAsync(organization, job, "Kalem " + number, amount, invoiceDate);
        var invoiceId = await factory.AddInvoiceAsync(organization, job, itemId, number, invoiceDate, termDays, cancelled);
        foreach (var collection in collections)
        {
            await factory.AddCollectionAsync(organization, job, invoiceId, collection.Date, collection.Amount, collection.Cancelled);
        }

        return invoiceId;
    }

    /// <summary>
    /// The worked example of AC-1, AC-2 and AC-5 on a fresh organization, clock at <see cref="Today"/>:
    /// Tahsil edilen 680000.50, Ödenen gider 360750.50 (Bu çeyrek), overdue 342000 over 3 invoices, 3 jobs, oldest 40 days;
    /// İŞ-003 (the Sales user's) alone: 180000, 1, 1, 20 days.
    /// </summary>
    public static async Task<KarneV2Example> SeedWorkedExampleAsync(this ScorecardApiFactory factory, string tag)
    {
        factory.Clock.SetUtcNow(Today);
        var organization = await factory.CreateOrganizationAsync(tag);
        var salesId = await factory.UserIdAsync(organization.SalesEmail);
        await factory.AddJobAsync(organization, 1000m, "İŞ-001 dolgu");
        var job2 = await factory.AddJobAsync(organization, 400000m, "İŞ-002");
        var job3 = await factory.AddJobAsync(organization, 180000m, "İŞ-003", responsibleId: salesId);
        var job4 = await factory.AddJobAsync(organization, 400000m, "İŞ-004");

        // Overdue invoices: FT-101 (due 19.11, 20 days), FT-102 (due 30.10, 40 days, 30000 collected 02.12), FT-106 (due 01.12, 8 days).
        await factory.AddInvoiceWithCollectionsAsync(organization, job3, "FT-101", 180000m, Date(2026, 10, 20), 30);
        await factory.AddInvoiceWithCollectionsAsync(organization, job4, "FT-102", 120000m, Date(2026, 10, 15), 15, false, (Date(2026, 12, 2), 30000m, false));
        await factory.AddInvoiceWithCollectionsAsync(organization, job2, "FT-106", 72000m, Date(2026, 11, 1), 30);

        // Not overdue: FT-103 is due today, FT-104 is fully collected (and carries a cancelled collection), FT-105 is cancelled,
        // FT-107 is fully collected on 30.09 (previous quarter).
        await factory.AddInvoiceWithCollectionsAsync(organization, job4, "FT-103", 72000m, Date(2026, 11, 9), 30);
        await factory.AddInvoiceWithCollectionsAsync(
            organization, job2, "FT-104", 650000.50m, Date(2026, 10, 1), 30, false,
            (Date(2026, 10, 15), 250000m, false), (Date(2026, 11, 5), 400000.50m, false), (Date(2026, 11, 20), 100000m, true));
        await factory.AddInvoiceWithCollectionsAsync(organization, job2, "FT-105", 50000m, Date(2026, 9, 1), 30, true);
        await factory.AddInvoiceWithCollectionsAsync(organization, job2, "FT-107", 75000m, Date(2026, 9, 1), 30, false, (Date(2026, 9, 30), 75000m, false));

        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 200000m, "2026-09-25", paidOn: "2026-10-03", jobId: job2.Id);
        await factory.AddExpenseAsync(organization, kira, 148250.50m, "2026-11-01", paidOn: "2026-11-10");
        await factory.AddExpenseAsync(organization, kira, 12500m, "2026-09-30", paidOn: "2026-10-01");
        await factory.AddExpenseAsync(organization, kira, 7777m, "2026-09-20", paidOn: "2026-09-30"); // paid in the previous quarter
        var toPay = await factory.AddExpenseAsync(organization, kira, 90000m, "2026-11-20", "TO_PAY", dueOn: "2026-12-20");

        return new KarneV2Example(organization, salesId, job2, job3, job4, toPay);
    }

    public static JsonElement CashFlowOf(this JsonElement karne) => karne.GetProperty("cashFlow");

    public static JsonElement OverdueOf(this JsonElement karne) => karne.GetProperty("overdue");

    public static decimal Money(this JsonElement element, string name) => element.GetProperty(name).GetDecimal();

    public static string? NoteOf(this JsonElement card) =>
        card.GetProperty("note").ValueKind == JsonValueKind.Null ? null : card.GetProperty("note").GetString();
}
