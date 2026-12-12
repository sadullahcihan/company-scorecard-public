using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Requirement 5: an item's state follows from its active facts, never typed.</summary>
[Trait("Category", "Unit")]
public class PlanItemStatesTests
{
    [Theory]
    [InlineData(null, 0d, PlanItemState.Planned)]
    [InlineData(null, 50d, PlanItemState.Planned)]
    [InlineData(156000d, 0d, PlanItemState.Invoiced)]
    [InlineData(156000d, 0.01d, PlanItemState.PartiallyCollected)]
    [InlineData(156000d, 155999.99d, PlanItemState.PartiallyCollected)]
    [InlineData(156000d, 156000d, PlanItemState.Collected)]
    public void StateOf_FollowsActiveInvoiceAndCollected(double? invoiced, double collected, PlanItemState expected)
    {
        var state = PlanItemStates.StateOf(invoiced is null ? null : (decimal)invoiced, (decimal)collected);

        state.ShouldBe(expected);
    }

    [Fact]
    public void StateOf_DecimalPrecision_HoldsAtTheKurus()
    {
        PlanItemStates.StateOf(0.30m, 0.10m + 0.20m).ShouldBe(PlanItemState.Collected);
        PlanItemStates.StateOf(0.30m, 0.10m + 0.19m).ShouldBe(PlanItemState.PartiallyCollected);
    }

    [Theory]
    [InlineData(PlanItemState.Planned, "PLANNED")]
    [InlineData(PlanItemState.Invoiced, "INVOICED")]
    [InlineData(PlanItemState.PartiallyCollected, "PARTIALLY_COLLECTED")]
    [InlineData(PlanItemState.Collected, "COLLECTED")]
    public void WireNames_AreScreamingSnake(PlanItemState state, string wire) =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseUpper.ConvertName(state.ToString()).ShouldBe(wire);
}
