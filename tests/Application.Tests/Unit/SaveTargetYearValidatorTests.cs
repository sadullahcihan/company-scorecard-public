using CompanyScorecard.Application.Features.Targets.Commands.SaveTargetYear;
using CompanyScorecard.Application.Features.Targets.Constants;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-5, server side: whole liras 0 to 999.999.999 (on numbers, plan R3), twelve months once each.</summary>
[Trait("Category", "Unit")]
public class SaveTargetYearValidatorTests
{
    private static readonly SaveTargetYearCommandValidator _validator = new();

    private static SaveTargetYearCommand Command(decimal? amount = 250000m, int index = 4)
    {
        var months = Enumerable.Range(1, 12).Select(m => new TargetMonthInput(m, m == index + 1 ? amount : 100m)).ToList();
        return new SaveTargetYearCommand(2026, null, months);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(250000)]
    [InlineData(999999999)]
    public void AC5_WholeLirasInRange_Accepted(decimal amount) => _validator.Validate(Command(amount)).IsValid.ShouldBeTrue();

    [Fact]
    public void AC5_NoTarget_IsAccepted() => _validator.Validate(Command(null)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(1000000000, TargetsMessages.AmountTooLarge)]
    [InlineData(200000.5, TargetsMessages.AmountFraction)]
    [InlineData(0.01, TargetsMessages.AmountFraction)]
    [InlineData(-50000, TargetsMessages.AmountNegative)]
    [InlineData(-0.5, TargetsMessages.AmountNegative)]
    [InlineData(1000000000.5, TargetsMessages.AmountFraction)]
    public void AC5_Refused_NamesTheMonthAndGivesOneMessage(double amount, string message)
    {
        var result = _validator.Validate(Command((decimal)amount, index: 4));

        var error = result.Errors.ShouldHaveSingleItem();
        error.PropertyName.ShouldBe("Months[4].Amount");
        error.ErrorMessage.ShouldBe(message);
    }

    [Fact]
    public void AC5_TwelveMonths_OnceEach()
    {
        _validator.Validate(new SaveTargetYearCommand(2026, null, [])).IsValid.ShouldBeFalse();
        _validator.Validate(new SaveTargetYearCommand(2026, null, Enumerable.Range(1, 11).Select(m => new TargetMonthInput(m, 1m)).ToList())).IsValid.ShouldBeFalse();
        _validator.Validate(new SaveTargetYearCommand(2026, null, Enumerable.Range(1, 12).Select(m => new TargetMonthInput(m == 12 ? 1 : m, 1m)).ToList())).IsValid.ShouldBeFalse();
        _validator.Validate(new SaveTargetYearCommand(2026, null, Enumerable.Range(0, 12).Select(m => new TargetMonthInput(m, 1m)).ToList())).IsValid.ShouldBeFalse();
    }
}
