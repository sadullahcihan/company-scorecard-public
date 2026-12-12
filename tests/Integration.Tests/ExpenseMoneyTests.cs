using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-16 (spec 0010 requirement 13): amounts are summed exactly in decimal by the server, stored with two decimals, never rounded.</summary>
[Trait("Category", "Integration")]
public class ExpenseMoneyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC16_Sum_148250_50_86500_12500_Is_247250_50()
    {
        var organization = await factory.StartAsync("money-sum");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await owner.CreateExpenseAsync(Body(kira, 148250.50m));
        await owner.CreateExpenseAsync(Body(kira, 86500m));
        await owner.CreateExpenseAsync(Body(kira, 12500m));

        var totals = (await owner.GetExpenseListAsync()).GetProperty("totals");

        totals.GetProperty("total").GetRawText().ShouldBe("247250.50");
        totals.GetProperty("paid").GetRawText().ShouldBe("247250.50");
        totals.GetProperty("byCategory").EnumerateArray().Single().GetProperty("amount").GetRawText().ShouldBe("247250.50");
    }

    [Fact]
    public async Task AC16_Sum_0_10_Plus_0_20_Is_0_30()
    {
        var organization = await factory.StartAsync("money-float");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await owner.CreateExpenseAsync(Body(kira, 0.10m));
        await owner.CreateExpenseAsync(ToPayBody(kira, 0.20m));

        var totals = (await owner.GetExpenseListAsync()).GetProperty("totals");

        // 0.1 + 0.2 is 0.30000000000000004 in floating point: the raw JSON text proves nothing went through a double.
        totals.GetProperty("total").GetRawText().ShouldBe("0.30");
        totals.GetProperty("paid").GetRawText().ShouldBe("0.10");
        totals.GetProperty("toPay").GetRawText().ShouldBe("0.20");
    }

    [Fact]
    public async Task AC16_AmountsAreStoredWithTwoDecimals_AndNeverRounded()
    {
        var organization = await factory.StartAsync("money-store");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var whole = await owner.CreateExpenseAsync(Body(kira, 12500m));
        var cents = await owner.CreateExpenseAsync(Body(kira, 148250.50m));
        var refused = await owner.PostExpenseAsync(Body(kira, 10.005m));

        whole.GetProperty("amount").GetRawText().ShouldBe("12500.00");
        cents.GetProperty("amount").GetRawText().ShouldBe("148250.50");
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest); // never rounded: an input with a third decimal is refused
        var stored = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().Where(e => e.OrganizationId == organization.Id).OrderBy(e => e.Amount).Select(e => e.Amount).ToListAsync(Ct));
        stored.ShouldBe([12500.00m, 148250.50m]);
    }

    [Fact]
    public async Task AC16_ManySmallAmounts_SumExactly_AtTheLargestScale()
    {
        var organization = await factory.StartAsync("money-many");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        for (var index = 0; index < 20; index++)
        {
            await factory.AddExpenseAsync(organization, kira, 0.01m, "2026-12-01", paidOn: "2026-12-01");
        }

        await factory.AddExpenseAsync(organization, kira, 999_999_999.99m, "2026-12-01", paidOn: "2026-12-01");

        var totals = (await owner.GetExpenseListAsync()).GetProperty("totals");

        totals.GetProperty("total").GetRawText().ShouldBe("1000000000.19");
    }
}
