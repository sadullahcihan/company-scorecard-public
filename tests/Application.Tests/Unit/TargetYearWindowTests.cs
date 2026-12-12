using CompanyScorecard.Application.Features.Targets;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-14: the Yıl chip offers the previous, the current and the next year; anything else is refused.</summary>
[Trait("Category", "Unit")]
public class TargetYearWindowTests
{
    private static readonly DateOnly _today = new(2026, 12, 10);

    [Fact]
    public void AC14_Years_AreTwentyFiveTwentySixTwentySeven() =>
        TargetYearWindow.Years(_today).ShouldBe([2025, 2026, 2027]);

    [Theory]
    [InlineData(2025, true)]
    [InlineData(2026, true)]
    [InlineData(2027, true)]
    [InlineData(2024, false)]
    [InlineData(2028, false)]
    public void AC14_IsInside(int year, bool expected) => TargetYearWindow.IsInside(year, _today).ShouldBe(expected);

    [Theory]
    [InlineData("current", 2026)]
    [InlineData("2025", 2025)]
    [InlineData("2099", 2099)]
    [InlineData("26", null)]
    [InlineData("20x6", null)]
    [InlineData("-2026", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Parse_AcceptsCurrentOrFourDigits(string? text, int? expected) =>
        TargetYearWindow.Parse(text, _today).ShouldBe(expected);

    [Fact]
    public void OnTheFirstOfJanuary_TheWindowMoves()
    {
        var january = new DateOnly(2027, 1, 1);
        TargetYearWindow.Years(january).ShouldBe([2026, 2027, 2028]);
        TargetYearWindow.IsInside(2025, january).ShouldBeFalse();
    }
}
