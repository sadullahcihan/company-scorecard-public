using CompanyScorecard.Application.Features.Jobs.Commands.SavePlan;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Queries.GetList;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class JobValidatorsTests
{
    private static readonly DateOnly _date = new(2026, 12, 31);

    private static PlanItemInput Item(string name = "Peşinat", string type = "INSTALLMENT", decimal amount = 100m) => new(null, name, type, _date, amount);

    private static SavePlanCommand Plan(params PlanItemInput[] items) => new(Guid.NewGuid(), items, 7u);

    public static TheoryData<string, PlanItemInput, string, string> InvalidItems() => new()
    {
        { "name missing", Item() with { Name = null }, "items[1].name", JobsMessages.ItemNameRequired },
        { "name blank", Item() with { Name = "   " }, "items[1].name", JobsMessages.ItemNameRequired },
        { "name 101", Item() with { Name = new string('a', 101) }, "items[1].name", JobsMessages.ItemNameTooLong },
        { "type missing", Item() with { Type = null }, "items[1].type", JobsMessages.ItemTypeInvalid },
        { "type unknown", Item() with { Type = "AYLIK" }, "items[1].type", JobsMessages.ItemTypeInvalid },
        { "date missing", Item() with { ExpectedDate = null }, "items[1].expectedDate", JobsMessages.ItemDateRequired },
        { "amount not a number", Item() with { Amount = null }, "items[1].amount", JobsMessages.AmountInvalid },
        { "amount zero", Item() with { Amount = 0m }, "items[1].amount", JobsMessages.AmountMustBePositive },
        { "amount negative", Item() with { Amount = -1m }, "items[1].amount", JobsMessages.AmountMustBePositive },
        { "amount over the maximum", Item() with { Amount = 1_000_000_000m }, "items[1].amount", JobsMessages.AmountTooLarge },
        { "amount three decimals", Item() with { Amount = 10.001m }, "items[1].amount", JobsMessages.AmountTooManyDecimals },
    };

    [Theory]
    [MemberData(nameof(InvalidItems))]
    public void AC3_PlanItemValidator_RejectsEachField(string caseName, PlanItemInput item, string property, string message)
    {
        var result = new SavePlanCommandValidator().Validate(Plan(Item(), item));

        result.IsValid.ShouldBeFalse(caseName);
        var error = result.Errors.ShouldHaveSingleItem(caseName);
        error.PropertyName.ShouldBe(property);
        error.ErrorMessage.ShouldBe(message);
    }

    [Fact]
    public void AC3_PlanValidator_AcceptsBoundaries_AndRefusesSixtyOneItems()
    {
        var validator = new SavePlanCommandValidator();

        validator.Validate(Plan(Enumerable.Range(0, 60).Select(_ => Item(amount: 0.01m)).ToArray())).IsValid.ShouldBeTrue();
        validator.Validate(Plan(Item(name: new string('a', 100), amount: 999_999_999.99m))).IsValid.ShouldBeTrue();
        validator.Validate(Plan(Item(type: "progress_payment"))).IsValid.ShouldBeTrue();

        var tooMany = validator.Validate(Plan(Enumerable.Range(0, 61).Select(_ => Item()).ToArray()));
        var error = tooMany.Errors.ShouldHaveSingleItem();
        error.PropertyName.ShouldBe("items");
        error.ErrorMessage.ShouldBe(JobsMessages.TooManyItems);
    }

    [Fact]
    public void AC3_PlanValidator_ItemsAndVersionAreRequired()
    {
        var validator = new SavePlanCommandValidator();

        var noItems = validator.Validate(new SavePlanCommand(Guid.NewGuid(), null, 1u));
        noItems.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe("items");

        var noVersion = validator.Validate(new SavePlanCommand(Guid.NewGuid(), [Item()], null));
        var error = noVersion.Errors.ShouldHaveSingleItem();
        error.PropertyName.ShouldBe("version");
        error.ErrorMessage.ShouldBe(JobsMessages.VersionRequired);
    }

    [Fact]
    public void AC3_PlanValidator_ReportsEveryBadItemWithItsOwnIndex()
    {
        var result = new SavePlanCommandValidator().Validate(Plan(Item(name: ""), Item(), Item(amount: 0m)));

        result.Errors.Select(e => e.PropertyName).ShouldBe(["items[0].name", "items[2].amount"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("open")]
    [InlineData("closed")]
    [InlineData("all")]
    [InlineData(null)]
    public void ListQuery_AcceptsStatusFilters(string? status) =>
        new GetListJobQueryValidator().Validate(new GetListJobQuery(status, null, null, null)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("weird", null, 0)]
    [InlineData(null, "weird", 0)]
    [InlineData(null, null, -1)]
    [InlineData(null, null, 100_001)]
    public void ListQuery_RefusesBadFilters(string? status, string? collection, int pageIndex) =>
        new GetListJobQueryValidator().Validate(new GetListJobQuery(status, null, collection, null, pageIndex)).IsValid.ShouldBeFalse();
}
