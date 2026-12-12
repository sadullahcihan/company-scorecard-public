using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Requirements 4, 10 and 13 as pure decimal rules.</summary>
[Trait("Category", "Unit")]
public class JobFiguresTests
{
    [Fact]
    public void Remaining_IsContractMinusCollected_EvenWhenNotInvoiced() =>
        JobFigures.Remaining(395000.00m, 100000.10m).ShouldBe(294999.90m);

    [Theory]
    [InlineData(100000.00, 60000.00, 40000.00)] // 40.000 short
    [InlineData(100000.00, 100000.01, -0.01)] // one kurus over
    [InlineData(100000.00, 100000.00, 0)]
    [InlineData(100000.00, 0, 100000.00)] // no plan
    public void PlanDifference_IsContractMinusPlan(double contract, double plan, double expected) =>
        JobFigures.PlanDifference((decimal)contract, (decimal)plan).ShouldBe((decimal)expected);

    [Fact]
    public void PlanDifference_SumOfThirds_IsExactInDecimal()
    {
        var plan = 33333.33m + 33333.33m + 33333.33m;

        JobFigures.PlanDifference(100000.00m, plan).ShouldBe(0.01m);
        (0.10m + 0.20m).ShouldBe(0.30m);
    }

    [Fact]
    public void StatusOf_NoPlan_IsActive() =>
        JobFigures.StatusOf(1000m, hasPlan: false, planAmount: 0m, [PlanItemState.Collected]).ShouldBe(JobStatus.Active);

    [Fact]
    public void StatusOf_PlanFullyCollected_IsCompleted() =>
        JobFigures.StatusOf(1000m, hasPlan: true, planAmount: 1000m, [PlanItemState.Collected, PlanItemState.Collected]).ShouldBe(JobStatus.Completed);

    [Theory]
    [InlineData(PlanItemState.Planned)]
    [InlineData(PlanItemState.Invoiced)]
    [InlineData(PlanItemState.PartiallyCollected)]
    public void StatusOf_AnyItemNotCollected_IsActive(PlanItemState notDone) =>
        JobFigures.StatusOf(1000m, hasPlan: true, planAmount: 1000m, [PlanItemState.Collected, notDone]).ShouldBe(JobStatus.Active);

    [Fact]
    public void StatusOf_PlanNotEqualToContract_IsActive() =>
        JobFigures.StatusOf(1000m, hasPlan: true, planAmount: 999.99m, [PlanItemState.Collected]).ShouldBe(JobStatus.Active);

    [Fact]
    public void OverdueAmount_SumsRemainingOfOverdueInvoicesOnly()
    {
        var today = new DateOnly(2026, 11, 28);
        var invoices = new[]
        {
            new InvoiceFact(Amount: 156000m, Collected: 56000m, DueDate: new DateOnly(2026, 11, 27)), // overdue, 100.000 left
            new InvoiceFact(Amount: 50000m, Collected: 0m, DueDate: new DateOnly(2026, 11, 28)), // due today: not overdue
            new InvoiceFact(Amount: 20000m, Collected: 20000m, DueDate: new DateOnly(2026, 10, 1)), // paid
        };

        JobFigures.OverdueAmount(invoices, today).ShouldBe(100000m);
    }

    [Fact]
    public void Figures_ForOneJob_FollowRequirement10()
    {
        var invoices = new[]
        {
            new InvoiceFact(100m, 40m, new DateOnly(2026, 11, 1)),
            new InvoiceFact(50m, 50m, new DateOnly(2026, 11, 1)),
        };

        JobFigures.Invoiced(invoices).ShouldBe(150m);
        JobFigures.Collected(invoices).ShouldBe(90m);
    }
}
