using CompanyScorecard.Application.Features.Scorecard;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-4: won / (won + lost), a whole percent, halves away from zero; abandoned quotes are not in it.</summary>
[Trait("Category", "Unit")]
public class WinRateTests
{
    [Theory]
    [InlineData(4, 3, 57)] // 4/7 = 57.14
    [InlineData(1, 1, 50)]
    [InlineData(11, 8, 58)] // 11/19 = 57.89
    [InlineData(1, 7, 13)] // 12.5 rounds away from zero, not to even (12)
    [InlineData(3, 5, 38)] // 37.5 → 38 (to-even would give 38 as well; 1/8 above is the discriminating case)
    [InlineData(5, 3, 63)] // 62.5 → 63
    [InlineData(0, 4, 0)]
    [InlineData(6, 0, 100)]
    public void AC4_WinRate_Rounds_4of7_1of2_11of19_HalvesAwayFromZero(int won, int lost, int expected) =>
        WinRate.Percent(won, lost).ShouldBe(expected);

    [Fact]
    public void AC4_NoWonOrLost_IsNullWithoutDivisionError() => WinRate.Percent(0, 0).ShouldBeNull();
}
