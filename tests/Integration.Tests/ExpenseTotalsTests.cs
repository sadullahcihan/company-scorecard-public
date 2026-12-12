using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-7 (spec 0010 requirement 6): the totals cover the whole filtered set and add up exactly; the server computes them.</summary>
[Trait("Category", "Integration")]
public class ExpenseTotalsTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC7_TotalsCoverWholeFilteredSet_Page2EqualsPage1()
    {
        var organization = await factory.StartAsync("totals-pages");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");
        for (var index = 0; index < 60; index++)
        {
            var status = index % 3 == 0 ? "TO_PAY" : "PAID";
            await factory.AddExpenseAsync(organization, index % 2 == 0 ? kira : malzeme, 100m + index, "2026-12-01", status, paidOn: "2026-12-01", dueOn: index % 6 == 0 ? "2026-12-02" : "2026-12-30");
        }

        var first = await owner.GetExpenseListAsync("period=month&pageIndex=0");
        var second = await owner.GetExpenseListAsync("period=month&pageIndex=1");

        first.GetProperty("items").GetArrayLength().ShouldBe(50);
        second.GetProperty("items").GetArrayLength().ShouldBe(10);
        second.GetProperty("totals").GetRawText().ShouldBe(first.GetProperty("totals").GetRawText());
        var totals = first.GetProperty("totals");
        totals.GetProperty("count").GetInt32().ShouldBe(60);
        totals.GetProperty("total").GetDecimal().ShouldBe(Enumerable.Range(0, 60).Sum(i => 100m + i));
        totals.GetProperty("toPay").GetDecimal().ShouldBe(Enumerable.Range(0, 60).Where(i => i % 3 == 0).Sum(i => 100m + i));
        totals.GetProperty("overdueCount").GetInt32().ShouldBe(Enumerable.Range(0, 60).Count(i => i % 6 == 0));
    }

    [Fact]
    public async Task AC7_PaidPlusToPayEqualsTotal_CategoriesEqualTotal()
    {
        var organization = await factory.StartAsync("totals-add-up");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");
        var personel = await factory.CategoryIdAsync(organization, "Personel");
        await factory.AddExpenseAsync(organization, kira, 148250.50m, "2026-12-01", paidOn: "2026-12-01");
        await factory.AddExpenseAsync(organization, malzeme, 86500m, "2026-12-02", "TO_PAY", dueOn: "2026-12-05");
        await factory.AddExpenseAsync(organization, malzeme, 12500.25m, "2026-12-03", "TO_PAY", dueOn: "2026-12-30");
        await factory.AddExpenseAsync(organization, personel, 0.07m, "2026-12-04", paidOn: "2026-12-04");

        var totals = (await owner.GetExpenseListAsync()).GetProperty("totals");

        var total = totals.GetProperty("total").GetDecimal();
        total.ShouldBe(247250.82m);
        (totals.GetProperty("paid").GetDecimal() + totals.GetProperty("toPay").GetDecimal()).ShouldBe(total);
        totals.GetProperty("paid").GetRawText().ShouldBe("148250.57");
        totals.GetProperty("toPay").GetRawText().ShouldBe("99000.25");
        totals.GetProperty("overdueAmount").GetRawText().ShouldBe("86500.00");
        var categories = totals.GetProperty("byCategory").EnumerateArray().ToList();
        categories.Sum(c => c.GetProperty("amount").GetDecimal()).ShouldBe(total);
        categories.Sum(c => c.GetProperty("count").GetInt32()).ShouldBe(totals.GetProperty("count").GetInt32());

        // Largest first (the category card's bars).
        categories.Select(c => c.GetProperty("name").GetString()).ShouldBe(["Kira", "Malzeme", "Personel"]);
    }

    [Fact]
    public async Task AC7_TotalsFollowTheFilters_NotOnlyThePage()
    {
        var organization = await factory.StartAsync("totals-filtered");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");
        await factory.AddExpenseAsync(organization, kira, 10m, "2026-12-01", paidOn: "2026-12-01");
        await factory.AddExpenseAsync(organization, malzeme, 20m, "2026-12-02", paidOn: "2026-12-02");
        await factory.AddExpenseAsync(organization, malzeme, 30m, "2026-10-02", paidOn: "2026-10-02");

        var month = (await owner.GetExpenseListAsync($"period=month&categoryId={malzeme}")).GetProperty("totals");
        var empty = (await owner.GetExpenseListAsync("period=month&search=yok-boyle-bir-sey")).GetProperty("totals");

        month.GetProperty("count").GetInt32().ShouldBe(1);
        month.GetProperty("total").GetRawText().ShouldBe("20.00");
        month.GetProperty("byCategory").GetArrayLength().ShouldBe(1);
        empty.GetProperty("count").GetInt32().ShouldBe(0);
        empty.GetProperty("total").GetDecimal().ShouldBe(0m);
        empty.GetProperty("byCategory").GetArrayLength().ShouldBe(0);
    }
}
