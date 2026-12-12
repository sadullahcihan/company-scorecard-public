using System.Globalization;
using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-2: one message per invalid field; the boundary values are accepted.</summary>
[Trait("Category", "Unit")]
public class ExpenseValidatorTests
{
    private static readonly DateOnly _today = new(2026, 12, 7);
    private static readonly Guid _category = Guid.NewGuid();

    private static ExpenseInput Valid() =>
        new(new DateOnly(2026, 12, 3), 148_250.50m, _category, "Anka Otomasyon Ltd.", "PLC ve sürücü seti", null, "TO_PAY", null, new DateOnly(2026, 12, 20));

    private static ExpenseInput ValidPaid() => Valid() with { PaymentStatus = "PAID", PaidOn = new DateOnly(2026, 12, 4), DueOn = null };

    private static List<ExpenseFieldError> All(ExpenseInput input)
    {
        var errors = new ExpenseInputValidator().Validate(input).Errors.Select(e => new ExpenseFieldError(e.PropertyName, e.ErrorMessage)).ToList();
        errors.AddRange(ExpenseDateRules.Check(input, _today));
        return errors;
    }

    public static TheoryData<string, ExpenseInput, string, string> Invalid() => new()
    {
        { "amount not a number", Valid() with { Amount = null }, "Amount", ExpensesMessages.AmountInvalid },
        { "amount zero", Valid() with { Amount = 0m }, "Amount", ExpensesMessages.AmountMustBePositive },
        { "amount negative", Valid() with { Amount = -1m }, "Amount", ExpensesMessages.AmountMustBePositive },
        { "amount over the maximum", Valid() with { Amount = 1_000_000_000m }, "Amount", ExpensesMessages.AmountTooLarge },
        { "amount one kuruş over the maximum", Valid() with { Amount = 1_000_000_000.00m }, "Amount", ExpensesMessages.AmountTooLarge },
        { "amount three decimals", Valid() with { Amount = 10.001m }, "Amount", ExpensesMessages.AmountTooManyDecimals },
        { "date missing", Valid() with { ExpenseDate = null }, "ExpenseDate", ExpensesMessages.ExpenseDateRequired },
        { "date tomorrow", Valid() with { ExpenseDate = new DateOnly(2026, 12, 8) }, "ExpenseDate", ExpensesMessages.ExpenseDateInFuture },
        { "date before 2020", Valid() with { ExpenseDate = new DateOnly(2019, 12, 31) }, "ExpenseDate", ExpensesMessages.ExpenseDateTooOld },
        { "category missing", Valid() with { CategoryId = null }, "CategoryId", ExpensesMessages.CategoryRequired },
        { "category empty guid", Valid() with { CategoryId = Guid.Empty }, "CategoryId", ExpensesMessages.CategoryRequired },
        { "paid without payment date", ValidPaid() with { PaidOn = null }, "PaidOn", ExpensesMessages.PaidOnRequired },
        { "paid with a future payment date", ValidPaid() with { PaidOn = new DateOnly(2026, 12, 8) }, "PaidOn", ExpensesMessages.PaidOnInFuture },
        { "to pay without due date", Valid() with { DueOn = null }, "DueOn", ExpensesMessages.DueOnRequired },
        { "to pay due before the expense date", Valid() with { DueOn = new DateOnly(2026, 12, 2) }, "DueOn", ExpensesMessages.DueOnBeforeExpenseDate },
        { "supplier over 120", Valid() with { Supplier = new string('a', 121) }, "Supplier", ExpensesMessages.SupplierTooLong },
        { "note over 500", Valid() with { Note = new string('a', 501) }, "Note", ExpensesMessages.NoteTooLong },
        { "status unknown", Valid() with { PaymentStatus = "OVERDUE" }, "PaymentStatus", ExpensesMessages.PaymentStatusInvalid },
        { "status missing", Valid() with { PaymentStatus = null }, "PaymentStatus", ExpensesMessages.PaymentStatusInvalid },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void AC2_InvalidInput_GivesOneMessagePerField(string caseName, ExpenseInput input, string property, string message)
    {
        var error = All(input).ShouldHaveSingleItem(caseName);

        error.Property.ShouldBe(property);
        error.Message.ShouldBe(message);
    }

    [Fact]
    public void AC2_ValidInput_HasNoError()
    {
        All(Valid()).ShouldBeEmpty();
        All(ValidPaid()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("999999999.99")]
    [InlineData("12500")]
    [InlineData("12500.5")]
    public void AC2_BoundaryAmounts_AreAccepted(string amount) =>
        All(Valid() with { Amount = decimal.Parse(amount, CultureInfo.InvariantCulture) }).ShouldBeEmpty();

    [Fact]
    public void AC2_BoundaryDates_TodayAnd_01_01_2020_AreAccepted()
    {
        All(Valid() with { ExpenseDate = _today, DueOn = _today }).ShouldBeEmpty();
        All(Valid() with { ExpenseDate = new DateOnly(2020, 1, 1), DueOn = new DateOnly(2020, 1, 1) }).ShouldBeEmpty();
        All(ValidPaid() with { ExpenseDate = _today, PaidOn = _today }).ShouldBeEmpty();
    }

    [Fact]
    public void AC2_BoundaryTextLengths_AreAccepted() =>
        All(Valid() with { Supplier = new string('a', 120), Note = new string('a', 500) }).ShouldBeEmpty();

    [Fact]
    public void AC2_ToPayDueOnTheExpenseDate_IsAccepted() =>
        All(Valid() with { DueOn = Valid().ExpenseDate }).ShouldBeEmpty();

    [Fact]
    public void AC2_PaymentDateBeforeTheExpenseDate_IsAccepted() =>
        All(ValidPaid() with { PaidOn = new DateOnly(2026, 11, 1) }).ShouldBeEmpty(); // spec Q3: only "not after today"

    [Fact]
    public void AC2_EveryInvalidFieldIsReportedTogether()
    {
        var input = new ExpenseInput(null, 0m, null, null, null, null, "TO_PAY", null, null);

        All(input).Select(e => e.Property).Distinct().ShouldBe(["Amount", "ExpenseDate", "CategoryId", "DueOn"], ignoreOrder: true);
    }

    [Theory]
    [InlineData("PAID", PaymentStatus.Paid)]
    [InlineData("TO_PAY", PaymentStatus.ToPay)]
    public void AC2_WireNames_RoundTrip(string name, PaymentStatus status)
    {
        ExpenseWireNames.TryParsePaymentStatus(name, out var parsed).ShouldBeTrue();
        parsed.ShouldBe(status);
        ExpenseWireNames.ToWire(status).ShouldBe(name);
    }

    [Theory]
    [InlineData("paid")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData(null)]
    public void AC2_WireNames_RefuseNumbersAndOtherText(string? name) =>
        ExpenseWireNames.TryParsePaymentStatus(name, out _).ShouldBeFalse();

    [Fact]
    public void AC4_EditPaidBackToToPay_ClearsPaidOn()
    {
        var (paidOn, dueOn) = ExpenseDateRules.Normalize(PaymentStatus.ToPay, new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 20));

        paidOn.ShouldBeNull();
        dueOn.ShouldBe(new DateOnly(2026, 12, 20));
    }

    [Fact]
    public void AC4_Paid_ClearsDueOn()
    {
        var (paidOn, dueOn) = ExpenseDateRules.Normalize(PaymentStatus.Paid, new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 20));

        paidOn.ShouldBe(new DateOnly(2026, 12, 4));
        dueOn.ShouldBeNull();
    }
}
