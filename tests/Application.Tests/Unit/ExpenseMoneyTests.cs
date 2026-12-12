using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-16: amounts are summed exactly in decimal; paid + to-pay = total and the categories add up to the total.</summary>
[Trait("Category", "Unit")]
public class ExpenseMoneyTests
{
    private static ExpenseCategoryGroup Group(string name, int count, decimal amount, decimal paid = 0m, decimal toPay = 0m, decimal overdue = 0m, int overdueCount = 0) =>
        new(Guid.NewGuid(), name, count, amount, paid, toPay, overdue, overdueCount);

    [Fact]
    public void AC16_Sum_148250_50_86500_12500_Is_247250_50()
    {
        var totals = ExpenseTotals.Combine(
        [
            Group("Malzeme", 1, 148_250.50m, toPay: 148_250.50m, overdue: 148_250.50m, overdueCount: 1),
            Group("Taşeron", 1, 86_500m, toPay: 86_500m),
            Group("Genel gider", 1, 12_500m, toPay: 12_500m),
        ]);

        totals.Total.ShouldBe(247_250.50m);
        totals.ToPay.ShouldBe(247_250.50m);
        totals.OverdueAmount.ShouldBe(148_250.50m);
        totals.OverdueCount.ShouldBe(1);
        totals.Count.ShouldBe(3);
    }

    [Fact]
    public void AC16_Sum_0_10_Plus_0_20_Is_0_30()
    {
        var totals = ExpenseTotals.Combine([Group("Kira", 1, 0.10m, paid: 0.10m), Group("Ulaşım", 1, 0.20m, toPay: 0.20m)]);

        totals.Total.ShouldBe(0.30m); // 0.1 + 0.2 in binary floating point is 0.30000000000000004
        (totals.Paid + totals.ToPay).ShouldBe(totals.Total);
        totals.ByCategory.Sum(c => c.Amount).ShouldBe(totals.Total);
    }

    [Fact]
    public void AC16_PaidPlusToPayEqualsTotal_CategoriesEqualTotal_AtTheLargestAmount()
    {
        var totals = ExpenseTotals.Combine(
        [
            Group("Personel", 1, 999_999_999.99m, paid: 999_999_999.99m),
            Group("Malzeme", 2, 999_999_999.98m, paid: 0.01m, toPay: 999_999_999.97m),
            Group("Kira", 1, 0.01m, toPay: 0.01m),
        ]);

        totals.Total.ShouldBe(1_999_999_999.98m);
        (totals.Paid + totals.ToPay).ShouldBe(totals.Total);
        totals.ByCategory.Sum(c => c.Amount).ShouldBe(totals.Total);
        totals.Total.ToString(System.Globalization.CultureInfo.InvariantCulture).ShouldBe("1999999999.98");
    }

    [Fact]
    public void AC16_NoGroups_IsAllZero()
    {
        var totals = ExpenseTotals.Combine([]);

        ExpenseTotals.Empty.Total.ShouldBe(0m);
        ExpenseTotals.Empty.ByCategory.ShouldBeEmpty();
        totals.Count.ShouldBe(0);
        totals.Total.ShouldBe(0m);
        totals.ByCategory.ShouldBeEmpty();
    }

    [Fact]
    public void AC16_CategoryRowsKeepTheGroupOrderAndCounts()
    {
        var personel = Group("Personel", 14, 312_400m);
        var malzeme = Group("Malzeme", 22, 148_250.50m);

        var totals = ExpenseTotals.Combine([personel, malzeme]);

        totals.ByCategory.Select(c => (c.Name, c.Count, c.Amount)).ShouldBe([("Personel", 14, 312_400m), ("Malzeme", 22, 148_250.50m)]);
        totals.Count.ShouldBe(36);
    }

    [Fact]
    public void AC16_PayloadKeepsTheExactAmountWithItsScale()
    {
        var snapshot = new ExpenseSnapshot(new DateOnly(2026, 12, 3), 148_250.50m, Guid.Empty, null, null, null, PaymentStatus.ToPay, null, new DateOnly(2026, 12, 5));

        ExpensePayload.Build(null, snapshot, false).ShouldContain("\"amount\":148250.50");
    }
}
