using CompanyScorecard.Application.Features.Scorecard;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0015: the pure parts of the two Karne v2 cards.</summary>
[Trait("Category", "Unit")]
public class KarneV2FiguresTests
{
    [Theory]
    [InlineData("680000.50", "360750.50", "319250.00")]
    [InlineData("30000", "150000", "-120000")]
    [InlineData("0.10", "0.30", "-0.20")]
    [InlineData("999999999.99", "0.01", "999999999.98")]
    [InlineData("500", "500", "0")]
    public void Result_IsDecimalDifference(string collected, string paid, string expected) =>
        KarneV2Figures.Result(Dec(collected), Dec(paid)).ShouldBe(Dec(expected));

    [Fact]
    public void Result_OfPointOnePlusPointTwoMinusPointThree_IsExactlyZero() =>
        KarneV2Figures.Result(0.10m + 0.20m, 0.30m).ShouldBe(0m);

    [Theory]
    [InlineData(false, 0, 0, "0", "NO_EXPENSE_YET")]
    [InlineData(false, 2, 0, "50000", "NO_EXPENSE_YET")] // no expense ever wins even with collections (R1)
    [InlineData(false, 0, 0, "-1", "NO_EXPENSE_YET")]
    [InlineData(true, 0, 0, "0", "NO_MOVEMENT")]
    [InlineData(true, 1, 0, "30000", null)]
    [InlineData(true, 0, 1, "-5000", "NEGATIVE")]
    [InlineData(true, 1, 1, "-120000", "NEGATIVE")]
    [InlineData(true, 1, 1, "0", null)] // equal amounts: a zero result, no note
    [InlineData(true, 3, 2, "319250", null)]
    public void CashFlowNote_Precedence(bool anyExpenseEver, int collectedCount, int paidCount, string result, string? expected) =>
        KarneV2Figures.CashFlowNote(anyExpenseEver, collectedCount, paidCount, Dec(result)).ShouldBe(expected);

    [Theory]
    [InlineData(3, true, null)]
    [InlineData(1, false, null)]
    [InlineData(0, true, "NONE_OVERDUE")]
    [InlineData(0, false, "NO_INVOICE_YET")]
    public void OverdueNote_Choice(int overdueInvoices, bool anyInvoice, string? expected) =>
        KarneV2Figures.OverdueNote(overdueInvoices, anyInvoice).ShouldBe(expected);

    [Theory]
    [InlineData("2026-12-09", "2026-10-30", 40)]
    [InlineData("2026-12-09", "2026-11-19", 20)]
    [InlineData("2026-12-09", "2026-12-01", 8)]
    [InlineData("2026-12-10", "2026-12-09", 1)] // the due date itself is not late; the next day is day 1
    [InlineData("2027-01-02", "2026-12-30", 3)] // across a year end
    public void OldestDays_WholeLocalDays(string today, string oldestDue, int expected) =>
        KarneV2Figures.OldestDays(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture), DateOnly.Parse(oldestDue, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(expected);

    [Fact]
    public void OldestDays_IsNullWhenNothingIsOverdue() =>
        KarneV2Figures.OldestDays(new DateOnly(2026, 12, 9), null).ShouldBeNull();

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
