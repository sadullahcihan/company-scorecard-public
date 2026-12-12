using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-1 to AC-4 and AC-11 (spec 0015): Gelir − gider on a cash basis, summed in the database.</summary>
[Trait("Category", "Integration")]
public class KarneCashFlowTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC1_CollectedInPeriod_ExcludesCancelledAndOutside()
    {
        var example = await factory.SeedWorkedExampleAsync("cf-ac1");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);

        var cashFlow = (await owner.GetKarneAsync("quarter")).CashFlowOf();

        cashFlow.Money("collected").ShouldBe(680000.50m);
    }

    [Fact]
    public async Task AC1_Oct1IsQ4_Sep30IsQ3()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("cf-boundary");
        var job = await factory.AddJobAsync(organization, 1000m);
        await factory.AddInvoiceWithCollectionsAsync(
            organization, job, "FT-B1", 1000m, Date(2026, 9, 1), 30, false,
            (Date(2026, 10, 1), 100m, false), (Date(2026, 9, 30), 20m, false), (Date(2026, 12, 31), 3m, false));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        // Quarter: 1 Oct and 31 Dec in, 30 Sep out.
        (await owner.GetKarneAsync("quarter")).CashFlowOf().Money("collected").ShouldBe(103m);
        // The year takes all three; December only the 31st.
        (await owner.GetKarneAsync("year")).CashFlowOf().Money("collected").ShouldBe(123m);
        (await owner.GetKarneAsync("month")).CashFlowOf().Money("collected").ShouldBe(3m);

        // The same dates one quarter earlier: 30 Sep is in Q3.
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 9, 30, 9, 0, 0, TimeSpan.Zero));
        owner = await factory.SignedInAsync(organization.OwnerEmail);
        (await owner.GetKarneAsync("quarter")).CashFlowOf().Money("collected").ShouldBe(20m);
    }

    [Fact]
    public async Task AC2_PaidExpensesByPaymentDate()
    {
        var example = await factory.SeedWorkedExampleAsync("cf-ac2");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);

        var cashFlow = (await owner.GetKarneAsync("quarter")).CashFlowOf();

        cashFlow.Money("paidExpenses").ShouldBe(360750.50m);
    }

    [Fact]
    public async Task AC2_PaidOn31Dec_IsInTheQuarter_PaidOn1Jan_IsOut()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("cf-ac2-end");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 1000m, "2026-12-30", paidOn: "2026-12-31"); // last day of Q4 and of the year: in
        await factory.AddExpenseAsync(organization, kira, 20m, "2026-12-31", paidOn: "2027-01-01"); // first day of the next period: out
        await factory.AddExpenseAsync(organization, kira, 300m, "2026-10-01", paidOn: "2026-10-01"); // first day of Q4: in
        await factory.AddExpenseAsync(organization, kira, 4m, "2026-09-30", paidOn: "2026-09-30"); // last day of Q3: out
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.GetKarneAsync("quarter")).CashFlowOf().Money("paidExpenses").ShouldBe(1300m);
        (await owner.GetKarneAsync("year")).CashFlowOf().Money("paidExpenses").ShouldBe(1304m);
        (await owner.GetKarneAsync("month")).CashFlowOf().Money("paidExpenses").ShouldBe(1000m);
    }

    [Fact]
    public async Task AC2_PayingTheOdenecekRaisesTo450750_50()
    {
        var example = await factory.SeedWorkedExampleAsync("cf-ac2b");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);
        var expense = await (await owner.GetExpenseAsync(example.ToPayExpenseId)).ReadJsonAsync();

        var paid = await owner.PayExpenseAsync(example.ToPayExpenseId, "2026-12-09", expense.VersionOf());
        paid.StatusCode.ShouldBe(HttpStatusCode.OK, await paid.Content.ReadAsStringAsync(Ct));

        (await owner.GetKarneAsync("quarter")).CashFlowOf().Money("paidExpenses").ShouldBe(450750.50m);
    }

    [Fact]
    public async Task AC3_Result_319250_00_AndNegativeDecember_AndZero()
    {
        var example = await factory.SeedWorkedExampleAsync("cf-ac3");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);

        var quarter = (await owner.GetKarneAsync("quarter")).CashFlowOf();
        quarter.Money("result").ShouldBe(319250.00m);
        quarter.NoteOf().ShouldBeNull();

        // December: 30000 collected, 150000 paid on 5 Dec → −120000, note NEGATIVE.
        var kira = await factory.CategoryIdAsync(example.Organization, "Kira");
        await factory.AddExpenseAsync(example.Organization, kira, 150000m, "2026-12-05", paidOn: "2026-12-05");
        var month = (await owner.GetKarneAsync("month")).CashFlowOf();
        month.Money("collected").ShouldBe(30000m);
        month.Money("paidExpenses").ShouldBe(150000m);
        month.Money("result").ShouldBe(-120000.00m);
        month.NoteOf().ShouldBe("NEGATIVE");

        // Equal amounts: a zero result, no note.
        var equalOrg = await factory.CreateOrganizationAsync("cf-ac3z");
        var job = await factory.AddJobAsync(equalOrg, 1000m);
        await factory.AddInvoiceWithCollectionsAsync(equalOrg, job, "FT-Z", 500m, Date(2026, 11, 1), 30, false, (Date(2026, 12, 3), 500m, false));
        await factory.AddExpenseAsync(equalOrg, await factory.CategoryIdAsync(equalOrg, "Kira"), 500m, "2026-12-03", paidOn: "2026-12-03");
        var zero = (await (await factory.SignedInAsync(equalOrg.OwnerEmail)).GetKarneAsync("month")).CashFlowOf();
        zero.Money("result").ShouldBe(0m);
        zero.NoteOf().ShouldBeNull();
    }

    [Fact]
    public async Task AC4_NoMovement_AllZeroWithNote()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("cf-ac4a");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 700m, "2026-06-01", paidOn: "2026-06-02"); // an expense exists, outside the period
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var cashFlow = (await owner.GetKarneAsync("quarter")).CashFlowOf();

        cashFlow.Money("collected").ShouldBe(0m);
        cashFlow.Money("paidExpenses").ShouldBe(0m);
        cashFlow.Money("result").ShouldBe(0m);
        cashFlow.NoteOf().ShouldBe("NO_MOVEMENT");
    }

    [Fact]
    public async Task AC4_NoExpenseEver_NoteUntilAnyExpenseExists()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("cf-ac4b");
        var job = await factory.AddJobAsync(organization, 1000m);
        await factory.AddInvoiceWithCollectionsAsync(organization, job, "FT-N1", 1000m, Date(2026, 11, 1), 30, false, (Date(2026, 11, 10), 1000m, false));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var before = (await owner.GetKarneAsync("quarter")).CashFlowOf();
        before.Money("collected").ShouldBe(1000m);
        before.Money("paidExpenses").ShouldBe(0m);
        before.Money("result").ShouldBe(1000m);
        before.NoteOf().ShouldBe("NO_EXPENSE_YET");

        // An expense of any status (here an unpaid one, outside any period) removes the line.
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 10m, "2025-01-01", "TO_PAY", dueOn: "2025-01-10");
        (await owner.GetKarneAsync("quarter")).CashFlowOf().NoteOf().ShouldBeNull();
    }

    [Fact]
    public async Task AC11_ExactDecimal_Sums()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var organization = await factory.CreateOrganizationAsync("cf-ac11");
        var job = await factory.AddJobAsync(organization, 1000m);
        await factory.AddInvoiceWithCollectionsAsync(
            organization, job, "FT-D1", 0.30m, Date(2026, 11, 1), 30, false, (Date(2026, 12, 1), 0.10m, false), (Date(2026, 12, 2), 0.20m, false));
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 0.30m, "2026-12-03", paidOn: "2026-12-03");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var small = (await owner.GetKarneAsync("month")).CashFlowOf();
        small.Money("collected").ShouldBe(0.30m);
        small.Money("result").ShouldBe(0.00m);
        small.GetProperty("result").GetRawText().ShouldBe("0.00");

        var big = await factory.CreateOrganizationAsync("cf-ac11b");
        var bigJob = await factory.AddJobAsync(big, 1000m);
        await factory.AddInvoiceWithCollectionsAsync(big, bigJob, "FT-D2", 999999999.99m, Date(2026, 11, 1), 30, false, (Date(2026, 12, 1), 999999999.99m, false));
        await factory.AddExpenseAsync(big, await factory.CategoryIdAsync(big, "Kira"), 0.01m, "2026-12-03", paidOn: "2026-12-03");
        var result = (await (await factory.SignedInAsync(big.OwnerEmail)).GetKarneAsync("month")).CashFlowOf();
        result.Money("result").ShouldBe(999999999.98m);
    }
}
