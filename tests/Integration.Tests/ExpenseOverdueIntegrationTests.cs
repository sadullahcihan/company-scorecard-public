using System.Net;
using System.Text.Json;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-5 (spec 0010 requirement 4): overdue is computed from today in the organization's zone (Europe/Istanbul), with a fixed clock.</summary>
[Trait("Category", "Integration")]
public class ExpenseOverdueIntegrationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static DateTimeOffset Utc(int month, int day, int hour, int minute = 0, int second = 0) => new(2026, month, day, hour, minute, second, TimeSpan.Zero);

    [Fact]
    public async Task AC5_FlipsAtIstanbulMidnight_20_59_59Utc_vs_21_00_00Utc()
    {
        var organization = await factory.StartAsync("overdue-flip");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var id = await factory.AddExpenseAsync(organization, kira, 1000m, "2026-12-01", "TO_PAY", dueOn: "2026-12-05");

        // 23:59:59 on the 5th in Istanbul: the due date itself is not overdue yet.
        factory.Clock.SetUtcNow(Utc(12, 5, 20, 59, 59));
        var before = await (await factory.SignedInAsync(organization.OwnerEmail)).GetExpenseAsync(id).ExpectAsync(HttpStatusCode.OK);
        before.GetProperty("isOverdue").GetBoolean().ShouldBeFalse();
        before.GetProperty("overdueDays").ValueKind.ShouldBe(JsonValueKind.Null);

        // One second later it is 00:00:00 on the 6th in Istanbul: overdue by one day.
        factory.Clock.SetUtcNow(Utc(12, 5, 21, 0, 0));
        var after = await (await factory.SignedInAsync(organization.OwnerEmail)).GetExpenseAsync(id).ExpectAsync(HttpStatusCode.OK);
        after.GetProperty("isOverdue").GetBoolean().ShouldBeTrue();
        after.GetProperty("overdueDays").GetInt32().ShouldBe(1);

        // Two days past due on the 7th.
        factory.Clock.SetUtcNow(Utc(12, 7, 9));
        var twoDays = await (await factory.SignedInAsync(organization.OwnerEmail)).GetExpenseAsync(id).ExpectAsync(HttpStatusCode.OK);
        twoDays.GetProperty("overdueDays").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AC5_OverdueFilterAndTotals_FollowTheSameClock()
    {
        var organization = await factory.StartAsync("overdue-filter");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var id = await factory.AddExpenseAsync(organization, kira, 1000m, "2026-12-01", "TO_PAY", dueOn: "2026-12-05");

        factory.Clock.SetUtcNow(Utc(12, 5, 20, 59, 59));
        var early = await (await factory.SignedInAsync(organization.OwnerEmail)).GetExpenseListAsync("period=month&payment=overdue");
        early.GetProperty("count").GetInt32().ShouldBe(0);
        early.GetProperty("totals").GetProperty("overdueCount").GetInt32().ShouldBe(0);

        factory.Clock.SetUtcNow(Utc(12, 5, 21, 0, 0));
        var late = await (await factory.SignedInAsync(organization.OwnerEmail)).GetExpenseListAsync("period=month&payment=overdue");
        late.ExpenseIdsOf().ShouldBe([id]);
        late.GetProperty("totals").GetProperty("overdueAmount").GetRawText().ShouldBe("1000.00");
        late.GetProperty("totals").GetProperty("overdueCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC5_PaidIsNeverOverdue()
    {
        var organization = await factory.StartAsync("overdue-paid");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var created = await owner.CreateExpenseAsync(ToPayBody(kira, 400m, "2026-11-01", "2026-11-10"));
        created.GetProperty("isOverdue").GetBoolean().ShouldBeTrue();

        var paid = await owner.PayExpenseAsync(created.IdOf(), "2026-12-01", created.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        paid.GetProperty("isOverdue").GetBoolean().ShouldBeFalse();
        paid.GetProperty("overdueDays").ValueKind.ShouldBe(JsonValueKind.Null);
        var overdueList = await owner.GetExpenseListAsync("period=all&payment=overdue");
        overdueList.GetProperty("count").GetInt32().ShouldBe(0);
        overdueList.GetProperty("totals").GetProperty("overdueAmount").GetDecimal().ShouldBe(0m);
    }

    [Fact]
    public async Task AC5_OverdueTotalsMatchRows()
    {
        var organization = await factory.StartAsync("overdue-totals");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");
        await factory.AddExpenseAsync(organization, kira, 100.10m, "2026-12-01", "TO_PAY", dueOn: "2026-12-06");   // overdue
        await factory.AddExpenseAsync(organization, malzeme, 200.20m, "2026-11-20", "TO_PAY", dueOn: "2026-11-30"); // overdue
        await factory.AddExpenseAsync(organization, kira, 300.30m, "2026-12-01", "TO_PAY", dueOn: "2026-12-07");   // due today: not overdue
        await factory.AddExpenseAsync(organization, kira, 400.40m, "2026-12-01", "TO_PAY", dueOn: "2026-12-31");   // not yet
        await factory.AddExpenseAsync(organization, kira, 500.50m, "2026-11-01", "PAID", paidOn: "2026-11-02");     // paid

        var all = await owner.GetExpenseListAsync("period=all");
        var overdueRows = all.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("isOverdue").GetBoolean()).ToList();
        var totals = all.GetProperty("totals");

        overdueRows.Count.ShouldBe(2);
        totals.GetProperty("overdueCount").GetInt32().ShouldBe(overdueRows.Count);
        totals.GetProperty("overdueAmount").GetDecimal().ShouldBe(overdueRows.Sum(r => r.GetProperty("amount").GetDecimal()));
        totals.GetProperty("overdueAmount").GetRawText().ShouldBe("300.30");
        (await owner.GetExpenseListAsync("period=all&payment=overdue")).ExpenseIdsOf().Length.ShouldBe(2);
    }
}
