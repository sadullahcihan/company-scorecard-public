using CompanyScorecard.Application.Features.Customers.Commands.Create;
using CompanyScorecard.Application.Features.Customers.Constants;
using CompanyScorecard.Application.Features.Quotes.Commands.AddRevision;
using CompanyScorecard.Application.Features.Quotes.Commands.Close;
using CompanyScorecard.Application.Features.Quotes.Commands.Create;
using CompanyScorecard.Application.Features.Quotes.Commands.Send;
using CompanyScorecard.Application.Features.Quotes.Commands.UpdateDraft;
using CompanyScorecard.Application.Features.Quotes.Constants;
using CompanyScorecard.Application.Features.Quotes.Queries.GetList;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class QuoteValidatorTests
{
    private static readonly Guid _customerId = Guid.NewGuid();
    private static readonly DateOnly _validUntil = new(2026, 12, 31);

    private static CreateQuoteCommand Valid() => new(_customerId, "Fabrika otomasyonu", 395000.50m, _validUntil, "Kapsam");

    public static TheoryData<string, CreateQuoteCommand, string, string> InvalidCreates() => new()
    {
        { "customer missing", Valid() with { CustomerId = null }, "CustomerId", QuotesMessages.CustomerRequired },
        { "customer empty", Valid() with { CustomerId = Guid.Empty }, "CustomerId", QuotesMessages.CustomerRequired },
        { "title missing", Valid() with { Title = null }, "Title", QuotesMessages.TitleRequired },
        { "title blank", Valid() with { Title = "   " }, "Title", QuotesMessages.TitleRequired },
        { "title too long", Valid() with { Title = new string('a', 201) }, "Title", QuotesMessages.TitleTooLong },
        { "amount not a number", Valid() with { Amount = null }, "Amount", QuotesMessages.AmountInvalid },
        { "amount zero", Valid() with { Amount = 0m }, "Amount", QuotesMessages.AmountMustBePositive },
        { "amount negative", Valid() with { Amount = -5m }, "Amount", QuotesMessages.AmountMustBePositive },
        { "amount over the maximum", Valid() with { Amount = 1_000_000_000m }, "Amount", QuotesMessages.AmountTooLarge },
        { "amount just over the maximum", Valid() with { Amount = 999_999_999.99m + 0.01m }, "Amount", QuotesMessages.AmountTooLarge },
        { "amount three decimals", Valid() with { Amount = 10.001m }, "Amount", QuotesMessages.AmountTooManyDecimals },
        { "validity missing", Valid() with { ValidUntil = null }, "ValidUntil", QuotesMessages.ValidUntilRequired },
        { "scope too long", Valid() with { ScopeNote = new string('a', 2001) }, "ScopeNote", QuotesMessages.ScopeNoteTooLong },
    };

    [Theory]
    [MemberData(nameof(InvalidCreates))]
    public void AC2_CreateQuoteValidator_RejectsEachInvalidField(string caseName, CreateQuoteCommand command, string property, string message)
    {
        var result = new CreateQuoteCommandValidator().Validate(command);

        result.IsValid.ShouldBeFalse(caseName);
        var error = result.Errors.ShouldHaveSingleItem(caseName);
        error.PropertyName.ShouldBe(property);
        error.ErrorMessage.ShouldBe(message);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("999999999.99")]
    [InlineData("12500")]
    [InlineData("12500.5")]
    public void AC2_CreateQuoteValidator_AcceptsBoundaryAmounts(string amount) =>
        new CreateQuoteCommandValidator().Validate(Valid() with { Amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) })
            .IsValid.ShouldBeTrue();

    [Fact]
    public void AC2_CreateQuoteValidator_ReportsEveryInvalidFieldTogether()
    {
        var result = new CreateQuoteCommandValidator().Validate(new CreateQuoteCommand(null, null, null, null, null));

        result.Errors.Select(e => e.PropertyName).Distinct().ShouldBe(["CustomerId", "Title", "Amount", "ValidUntil"], ignoreOrder: true);
    }

    [Fact]
    public void AC2_UpdateDraftValidator_RequiresTheSameFieldsAndAVersion()
    {
        var valid = new UpdateDraftQuoteCommand(Guid.NewGuid(), _customerId, "t", 1m, _validUntil, null, 7u);
        new UpdateDraftQuoteCommandValidator().Validate(valid).IsValid.ShouldBeTrue();

        new UpdateDraftQuoteCommandValidator().Validate(valid with { Version = null }).Errors
            .ShouldHaveSingleItem().PropertyName.ShouldBe("Version");
        new UpdateDraftQuoteCommandValidator().Validate(valid with { Amount = 0m }).Errors
            .ShouldHaveSingleItem().PropertyName.ShouldBe("Amount");
    }

    [Fact]
    public void AC5_RevisionValidator_RequiresANoteWithinLimits()
    {
        var valid = new AddQuoteRevisionCommand(Guid.NewGuid(), 2m, _validUntil, null, "Fiyat güncellendi", 1u);
        new AddQuoteRevisionCommandValidator().Validate(valid).IsValid.ShouldBeTrue();

        foreach (var note in new[] { null, "", "   " })
        {
            var error = new AddQuoteRevisionCommandValidator().Validate(valid with { ChangeNote = note }).Errors.ShouldHaveSingleItem();
            error.PropertyName.ShouldBe("ChangeNote");
            error.ErrorMessage.ShouldBe(QuotesMessages.ChangeNoteRequired);
        }

        new AddQuoteRevisionCommandValidator().Validate(valid with { ChangeNote = new string('a', 1001) }).Errors
            .ShouldHaveSingleItem().ErrorMessage.ShouldBe(QuotesMessages.ChangeNoteTooLong);
        new AddQuoteRevisionCommandValidator().Validate(valid with { ChangeNote = new string('a', 1000) }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AC6_CloseValidator_LostNeedsAReason_AbandonedAndWonNeedNone()
    {
        var id = Guid.NewGuid();
        var validator = new CloseQuoteCommandValidator();

        validator.Validate(new CloseQuoteCommand(id, "LOST", null, null, 1u)).Errors
            .ShouldHaveSingleItem().ErrorMessage.ShouldBe(QuotesMessages.LostReasonRequired);
        foreach (var reason in new[] { "PRICE", "COMPETITOR", "TIMING", "OTHER" })
        {
            validator.Validate(new CloseQuoteCommand(id, "LOST", reason, "Rakip daha ucuz", 1u)).IsValid.ShouldBeTrue(reason);
        }

        validator.Validate(new CloseQuoteCommand(id, "LOST", "99", null, 1u)).IsValid.ShouldBeFalse();
        validator.Validate(new CloseQuoteCommand(id, "LOST", "BUDGET", null, 1u)).IsValid.ShouldBeFalse();
        validator.Validate(new CloseQuoteCommand(id, "ABANDONED", null, null, 1u)).IsValid.ShouldBeTrue();
        validator.Validate(new CloseQuoteCommand(id, "WON", null, null, 1u)).IsValid.ShouldBeTrue();
        validator.Validate(new CloseQuoteCommand(id, "0", null, null, 1u)).IsValid.ShouldBeFalse();
        validator.Validate(new CloseQuoteCommand(id, null, null, null, 1u)).IsValid.ShouldBeFalse();
        validator.Validate(new CloseQuoteCommand(id, "LOST", "OTHER", new string('a', 501), 1u)).IsValid.ShouldBeFalse();
        validator.Validate(new CloseQuoteCommand(id, "WON", null, null, null)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void SendValidator_RequiresAVersion()
    {
        new SendQuoteCommandValidator().Validate(new SendQuoteCommand(Guid.NewGuid(), 3u)).IsValid.ShouldBeTrue();
        new SendQuoteCommandValidator().Validate(new SendQuoteCommand(Guid.NewGuid(), null)).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("open", true)]
    [InlineData("closed", true)]
    [InlineData("all", true)]
    [InlineData("ALL", false)]
    [InlineData("won", false)]
    public void AC8_ListValidator_StatusFilter(string? status, bool valid) =>
        new GetListQuoteQueryValidator().Validate(new GetListQuoteQuery(status, null, null)).IsValid.ShouldBe(valid);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(100_000, true)]
    [InlineData(100_001, false)]
    public void AC8_ListValidator_PageIndexRange(int pageIndex, bool valid) =>
        new GetListQuoteQueryValidator().Validate(new GetListQuoteQuery(null, null, null, pageIndex)).IsValid.ShouldBe(valid);

    [Fact]
    public void AC3_CreateCustomerValidator_LimitsTags()
    {
        var validator = new CreateCustomerCommandValidator();

        validator.Validate(new CreateCustomerCommand("A", null, Enumerable.Range(0, 10).Select(i => $"t{i}").ToArray())).IsValid.ShouldBeTrue();
        validator.Validate(new CreateCustomerCommand("A", null, Enumerable.Range(0, 11).Select(i => $"t{i}").ToArray())).Errors
            .ShouldHaveSingleItem().ErrorMessage.ShouldBe(CustomersMessages.TagsInvalid);
        validator.Validate(new CreateCustomerCommand("A", null, [new string('a', 41)])).IsValid.ShouldBeFalse();
        validator.Validate(new CreateCustomerCommand("A", null, [new string('a', 40)])).IsValid.ShouldBeTrue();
    }
}
