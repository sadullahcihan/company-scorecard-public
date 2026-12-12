using CompanyScorecard.Application.Features.Jobs.Collections;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Invoices;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Features.Jobs.Terms;
using CompanyScorecard.Domain.Entities;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-5, AC-6, AC-8 and the term of AC-7 at the validator and rule level (the API answers are in the integration tests).</summary>
[Trait("Category", "Unit")]
public class JobMoneyValidatorsTests
{
    private static readonly DateOnly _today = new(2026, 12, 7);

    private static RecordInvoiceCommand Invoice(string? number = "FT-1", DateOnly? date = null, decimal? amount = 100m) =>
        new(Guid.NewGuid(), Guid.NewGuid(), number, date ?? _today, amount, 3u);

    private static RecordCollectionCommand Collection(DateOnly? date = null, decimal? amount = 10m, string? note = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), date ?? _today, amount, note, 3u);

    public static TheoryData<string, RecordInvoiceCommand, string, string> InvalidInvoices() => new()
    {
        { "number null", Invoice(number: null), "number", JobsMessages.InvoiceNumberRequired },
        { "number blank", Invoice(number: "  "), "number", JobsMessages.InvoiceNumberRequired },
        { "number 41", Invoice(number: new string('F', 41)), "number", JobsMessages.InvoiceNumberTooLong },
        { "date missing", Invoice() with { InvoiceDate = null }, "invoiceDate", JobsMessages.InvoiceDateRequired },
        { "amount not a number", Invoice(amount: null), "amount", JobsMessages.AmountInvalid },
        { "amount zero", Invoice(amount: 0m), "amount", JobsMessages.AmountMustBePositive },
        { "amount over the maximum", Invoice(amount: 1_000_000_000m), "amount", JobsMessages.AmountTooLarge },
        { "amount three decimals", Invoice(amount: 1.001m), "amount", JobsMessages.AmountTooManyDecimals },
        { "version missing", Invoice() with { Version = null }, "version", JobsMessages.VersionRequired },
    };

    [Theory]
    [MemberData(nameof(InvalidInvoices))]
    public void AC5_InvoiceValidator_RejectsEachField(string caseName, RecordInvoiceCommand command, string property, string message)
    {
        var error = new RecordInvoiceCommandValidator().Validate(command).Errors.ShouldHaveSingleItem(caseName);

        error.PropertyName.ShouldBe(property);
        error.ErrorMessage.ShouldBe(message);
    }

    [Fact]
    public void AC5_InvoiceValidator_AcceptsFortyCharactersWithSurroundingSpaces_AndTheMaximumAmount() =>
        new RecordInvoiceCommandValidator().Validate(Invoice(number: " " + new string('F', 40) + " ", amount: 999_999_999.99m)).IsValid.ShouldBeTrue();

    public static TheoryData<string, RecordCollectionCommand, string, string> InvalidCollections() => new()
    {
        { "date missing", Collection() with { Date = null }, "date", JobsMessages.CollectionDateRequired },
        { "amount not a number", Collection(amount: null), "amount", JobsMessages.AmountInvalid },
        { "amount zero", Collection(amount: 0m), "amount", JobsMessages.AmountMustBePositive },
        { "amount negative", Collection(amount: -1m), "amount", JobsMessages.AmountMustBePositive },
        { "amount three decimals", Collection(amount: 0.001m), "amount", JobsMessages.AmountTooManyDecimals },
        { "note 201", Collection(note: new string('n', 201)), "note", JobsMessages.NoteTooLong },
        { "version missing", Collection() with { Version = null }, "version", JobsMessages.VersionRequired },
    };

    [Theory]
    [MemberData(nameof(InvalidCollections))]
    public void AC6_CollectionValidator_RejectsEachField(string caseName, RecordCollectionCommand command, string property, string message)
    {
        var error = new RecordCollectionCommandValidator().Validate(command).Errors.ShouldHaveSingleItem(caseName);

        error.PropertyName.ShouldBe(property);
        error.ErrorMessage.ShouldBe(message);
    }

    [Fact]
    public void AC6_CollectionValidator_AcceptsNoNote_AndANoteOf200() =>
        new[] { Collection(note: null), Collection(note: new string('n', 200)), Collection(amount: 0.01m) }
            .ShouldAllBe(c => new RecordCollectionCommandValidator().Validate(c).IsValid);

    [Theory]
    [InlineData(null, "İptal gerekçesi gerekli.")]
    [InlineData("", "İptal gerekçesi gerekli.")]
    [InlineData("   ", "İptal gerekçesi gerekli.")]
    public void AC8_CancelValidators_RequireAReason(string? reason, string message)
    {
        var invoice = new CancelInvoiceCommandValidator().Validate(new CancelInvoiceCommand(Guid.NewGuid(), Guid.NewGuid(), reason, 1u)).Errors.ShouldHaveSingleItem();
        var collection = new CancelCollectionCommandValidator().Validate(new CancelCollectionCommand(Guid.NewGuid(), Guid.NewGuid(), reason, 1u)).Errors.ShouldHaveSingleItem();

        invoice.PropertyName.ShouldBe("reason");
        invoice.ErrorMessage.ShouldBe(message);
        collection.PropertyName.ShouldBe("reason");
        collection.ErrorMessage.ShouldBe(message);
    }

    [Fact]
    public void AC8_CancelValidators_AcceptReasonOf200_RefuseReasonOf201()
    {
        new CancelInvoiceCommandValidator().Validate(new CancelInvoiceCommand(Guid.NewGuid(), Guid.NewGuid(), new string('g', 200), 1u)).IsValid.ShouldBeTrue();
        new CancelCollectionCommandValidator().Validate(new CancelCollectionCommand(Guid.NewGuid(), Guid.NewGuid(), new string('g', 201), 1u))
            .Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(JobsMessages.ReasonTooLong);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(365, true)]
    [InlineData(-1, false)]
    [InlineData(366, false)]
    public void AC7_TermValidator_AcceptsZeroTo365(int days, bool valid) =>
        new ChangePaymentTermCommandValidator().Validate(new ChangePaymentTermCommand(Guid.NewGuid(), days, 1u)).IsValid.ShouldBe(valid);

    [Fact]
    public void AC7_TermValidator_RequiresTheNumber() =>
        new ChangePaymentTermCommandValidator().Validate(new ChangePaymentTermCommand(Guid.NewGuid(), null, 1u))
            .Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(JobsMessages.TermInvalid);

    [Fact]
    public void AC6_Overpayment_NamesTheRemaining_AndOneKurusOverIsRefused()
    {
        var rules = new JobBusinessRules();
        var invoice = new Invoice { InvoiceDate = new DateOnly(2026, 11, 20), Amount = 156000m };

        rules.CollectionShouldBeValid(invoice, _today, _today, 156000m, 156000m); // exactly the remaining
        var over = Should.Throw<ValidationException>(() => rules.CollectionShouldBeValid(invoice, _today, _today, 200000m, 156000m));

        var error = over.Errors.ShouldHaveSingleItem();
        error.Property.ShouldBe("amount");
        error.Errors.ShouldBe(["Tahsilat tutarı kalan tutarı (₺156.000,00) aşıyor."]);
        Should.Throw<ValidationException>(() => rules.CollectionShouldBeValid(invoice, _today, _today, 0.01m, 0m));
    }

    [Fact]
    public void AC6_CollectionDate_BetweenTheInvoiceDateAndToday_BothEndsAllowed()
    {
        var rules = new JobBusinessRules();
        var invoice = new Invoice { InvoiceDate = new DateOnly(2026, 11, 20), Amount = 100m };

        rules.CollectionShouldBeValid(invoice, new DateOnly(2026, 11, 20), _today, 1m, 100m);
        rules.CollectionShouldBeValid(invoice, _today, _today, 1m, 100m);
        Should.Throw<ValidationException>(() => rules.CollectionShouldBeValid(invoice, new DateOnly(2026, 11, 19), _today, 1m, 100m));
        Should.Throw<ValidationException>(() => rules.CollectionShouldBeValid(invoice, _today.AddDays(1), _today, 1m, 100m));
    }

    [Fact]
    public void AC5_InvoiceRules_ReportEveryFailingFieldAtOnce()
    {
        var rules = new JobBusinessRules();
        var item = new PlanItem { Name = "Taksit 2", Amount = 156000m };

        rules.InvoiceShouldBeValid(item, numberExists: false, invoiceDate: _today, today: _today, amount: 156000m);
        var many = Should.Throw<ValidationException>(() => rules.InvoiceShouldBeValid(item, true, _today.AddDays(1), _today, 155999.99m));

        many.Errors.Select(e => e.Property).ShouldBe(["number", "invoiceDate", "amount"], ignoreOrder: true);
        many.Errors.Single(e => e.Property == "amount").Errors.ShouldBe(["Fatura tutarı plan kaleminin tutarına (₺156.000,00) eşit olmalı."]);
        Should.Throw<BusinessException>(() => rules.ItemShouldHaveNoActiveInvoice(item, true)).Message.ShouldBe(JobsMessages.ItemAlreadyInvoiced("Taksit 2"));
    }
}
