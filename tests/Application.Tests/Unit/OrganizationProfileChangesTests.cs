using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class OrganizationProfileChangesTests
{
    [Fact]
    public void AC6_NothingChanged_NoChange() =>
        OrganizationProfileChanges.Detect("Boreas", 1, "Boreas", 1).ShouldBeEmpty();

    [Fact]
    public void AC6_NameChanged_OneNameChangedEvent_WithOldAndNew()
    {
        var change = OrganizationProfileChanges.Detect("Boreas", 1, "Boreas Ltd.", 1).ShouldHaveSingleItem();

        change.Event.ShouldBe(OrganizationEventType.NameChanged);
        change.Old.ShouldBe("Boreas");
        change.New.ShouldBe("Boreas Ltd.");
    }

    [Fact]
    public void AC6_MonthChanged_OneFiscalYearStartChangedEvent_WithOldAndNewNumbers()
    {
        var change = OrganizationProfileChanges.Detect("Boreas", 1, "Boreas", 4).ShouldHaveSingleItem();

        change.Event.ShouldBe(OrganizationEventType.FiscalYearStartChanged);
        change.Old.ShouldBe(1);
        change.New.ShouldBe(4);
    }

    [Fact]
    public void AC6_BothChanged_TwoEvents_NameFirst() =>
        OrganizationProfileChanges.Detect("A", 1, "B", 12).Select(c => c.Event)
            .ShouldBe([OrganizationEventType.NameChanged, OrganizationEventType.FiscalYearStartChanged]);

    [Fact]
    public void AC6_OnlyCaseOrInnerSpaceDiffers_IsAChange()
    {
        OrganizationProfileChanges.Detect("Boreas", 1, "BOREAS", 1).ShouldHaveSingleItem();
        OrganizationProfileChanges.Detect("A B", 1, "A  B", 1).ShouldHaveSingleItem();
    }
}
