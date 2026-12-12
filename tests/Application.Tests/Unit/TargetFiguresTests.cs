using CompanyScorecard.Application.Features.Targets;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>The pure figures of spec 0016 (AC-1, AC-3, AC-9, AC-10, AC-11).</summary>
[Trait("Category", "Unit")]
public class TargetFiguresTests
{
    [Theory]
    [InlineData(1, 8, 13)] // 12,5 → 13: halves away from zero
    [InlineData(1, 200, 1)] // 0,5 → 1
    [InlineData(1, 201, 0)] // 0,497 → 0
    [InlineData(150000, 180000, 83)]
    [InlineData(210000, 200000, 105)]
    [InlineData(400000.50, 280000, 143)]
    [InlineData(680000.50, 900000, 76)]
    [InlineData(2410000.50, 2670000, 90)]
    [InlineData(358000, 320000, 112)]
    [InlineData(30000, 320000, 9)]
    public void AC11_Percent_IsWholeHalvesAwayFromZero(double collected, double target, int expected) =>
        TargetFigures.Percent((decimal)collected, (decimal)target).ShouldBe(expected);

    [Fact]
    public void AC3_Percent_NoTargetOrZeroTarget_IsNull_NeverADivisionByZero()
    {
        TargetFigures.Percent(500m, null).ShouldBeNull();
        TargetFigures.Percent(500m, 0m).ShouldBeNull();
        TargetFigures.Percent(0m, 0m).ShouldBeNull();
    }

    [Fact]
    public void AC1_Difference_IsCollectedMinusTarget()
    {
        TargetFigures.Difference(150000m, 180000m).ShouldBe(-30000m);
        TargetFigures.Difference(400000.50m, 280000m).ShouldBe(120000.50m);
        TargetFigures.Difference(680000.50m, 900000m).ShouldBe(-219999.50m);
    }

    [Fact]
    public void AC11_Sums_AreExactDecimals_AndMaxTargetsDoNotOverflow()
    {
        TargetFigures.SumOrNull([0.10m, 0.20m]).ShouldBe(0.30m);
        TargetFigures.SumOrNull(Enumerable.Repeat<decimal?>(999_999_999m, 12)).ShouldBe(11_999_999_988m);
    }

    [Fact]
    public void AC3_Sum_OfNoValues_IsNull_AMissingMonthAddsNothing()
    {
        TargetFigures.SumOrNull([null, null]).ShouldBeNull();
        TargetFigures.SumOrNull([300000m, null, 280000m]).ShouldBe(580000m);
        TargetFigures.SumOrNull([0m]).ShouldBe(0m);
    }

    [Theory]
    [InlineData(-1, 100, "NO_TARGET")]
    [InlineData(0, 100, "ZERO_TARGET")]
    [InlineData(320000, 30000, "BELOW")]
    [InlineData(320000, 320000, "REACHED")]
    [InlineData(320000, 358000, "EXCEEDED")]
    public void AC10_State(int target, int collected, string expected) =>
        TargetFigures.State(target < 0 ? null : target, collected).ShouldBe(expected); // -1 = no target

    [Theory]
    [InlineData(2026, 12, 10, 2026, 12, 31, 22)]
    [InlineData(2026, 12, 31, 2026, 12, 31, 1)]
    [InlineData(2026, 12, 1, 2026, 12, 31, 31)]
    public void AC9_DaysLeft_IncludesToday(int ty, int tm, int td, int ey, int em, int ed, int expected) =>
        TargetFigures.DaysLeft(new DateOnly(ty, tm, td), new DateOnly(ey, em, ed)).ShouldBe(expected);

    [Fact]
    public void AC3_NotBegun_IsAMonthAfterToday()
    {
        var today = new DateOnly(2026, 12, 10);
        TargetFigures.NotBegun(new DateOnly(2026, 12, 1), today).ShouldBeFalse();
        TargetFigures.NotBegun(new DateOnly(2027, 1, 1), today).ShouldBeTrue();
        TargetFigures.NotBegun(new DateOnly(2026, 1, 1), today).ShouldBeFalse();
    }
}
