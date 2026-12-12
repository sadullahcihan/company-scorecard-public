using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Domain.Enums;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>
/// The fields of an expense write as the API receives them (spec 0010, requirements 1 and 3). Create and update
/// commands carry the same fields and validate them with <see cref="ExpenseInputValidator"/>; amount is null when the
/// JSON value was not a number (<c>JsonNumber</c>), the status is the API name (<c>PAID</c>/<c>TO_PAY</c>).
/// </summary>
public sealed record ExpenseInput(
    DateOnly? ExpenseDate,
    decimal? Amount,
    Guid? CategoryId,
    string? Supplier,
    string? Note,
    Guid? JobId,
    string? PaymentStatus,
    DateOnly? PaidOn,
    DateOnly? DueOn);

/// <summary>One message for one field; <c>Property</c> is the PascalCase name the ProblemDetails carries.</summary>
public sealed record ExpenseFieldError(string Property, string Message);

/// <summary>Field rules that need no clock: presence, amount, lengths, the status name and the date each status needs.</summary>
public sealed class ExpenseInputValidator : AbstractValidator<ExpenseInput>
{
    public const decimal MaxAmount = 999_999_999.99m;
    public const int SupplierMaxLength = 120;
    public const int NoteMaxLength = 500;

    public ExpenseInputValidator()
    {
        RuleFor(x => x.ExpenseDate).Must(date => date is not null).WithMessage(ExpensesMessages.ExpenseDateRequired);

        RuleFor(x => x.Amount).Cascade(CascadeMode.Stop)
            .Must(amount => amount is not null).WithMessage(ExpensesMessages.AmountInvalid)
            .Must(amount => amount > 0m).WithMessage(ExpensesMessages.AmountMustBePositive)
            .Must(amount => amount <= MaxAmount).WithMessage(ExpensesMessages.AmountTooLarge)
            .Must(amount => decimal.Round(amount!.Value, 2, MidpointRounding.AwayFromZero) == amount).WithMessage(ExpensesMessages.AmountTooManyDecimals);

        RuleFor(x => x.CategoryId).Must(id => id is { } value && value != Guid.Empty).WithMessage(ExpensesMessages.CategoryRequired);
        RuleFor(x => x.Supplier).MaximumLength(SupplierMaxLength).WithMessage(ExpensesMessages.SupplierTooLong);
        RuleFor(x => x.Note).MaximumLength(NoteMaxLength).WithMessage(ExpensesMessages.NoteTooLong);

        RuleFor(x => x.PaymentStatus)
            .Must(name => ExpenseWireNames.TryParsePaymentStatus(name, out _)).WithMessage(ExpensesMessages.PaymentStatusInvalid);

        When(x => IsStatus(x, PaymentStatus.Paid), () =>
            RuleFor(x => x.PaidOn).Must(date => date is not null).WithMessage(ExpensesMessages.PaidOnRequired));
        When(x => IsStatus(x, PaymentStatus.ToPay), () =>
            RuleFor(x => x.DueOn).Must(date => date is not null).WithMessage(ExpensesMessages.DueOnRequired));
    }

    private static bool IsStatus(ExpenseInput input, PaymentStatus expected) =>
        ExpenseWireNames.TryParsePaymentStatus(input.PaymentStatus, out var status) && status == expected;
}

/// <summary>
/// The rules that depend on "today" in the organization's zone (spec 0010, requirements 1 and 3): the expense date
/// is neither after today nor before 01.01.2020, a payment date is not after today, a due date is not before the
/// expense date. Today comes from <c>IOrganizationCalendar</c>; handlers raise the result as a <c>ValidationException</c>
/// with these properties (as spec 0006 does for <c>ValidUntil</c>). Dates that are missing are the validator's job.
/// </summary>
public static class ExpenseDateRules
{
    public static readonly DateOnly EarliestExpenseDate = new(2020, 1, 1);

    public static IReadOnlyList<ExpenseFieldError> Check(ExpenseInput input, DateOnly today)
    {
        var errors = new List<ExpenseFieldError>();
        if (input.ExpenseDate is { } expenseDate)
        {
            if (expenseDate > today)
            {
                errors.Add(new ExpenseFieldError("ExpenseDate", ExpensesMessages.ExpenseDateInFuture));
            }
            else if (expenseDate < EarliestExpenseDate)
            {
                errors.Add(new ExpenseFieldError("ExpenseDate", ExpensesMessages.ExpenseDateTooOld));
            }
        }

        if (!ExpenseWireNames.TryParsePaymentStatus(input.PaymentStatus, out var status))
        {
            return errors;
        }

        if (status == PaymentStatus.Paid && input.PaidOn is { } paidOn && paidOn > today)
        {
            errors.Add(new ExpenseFieldError("PaidOn", ExpensesMessages.PaidOnInFuture));
        }

        if (status == PaymentStatus.ToPay && input.DueOn is { } dueOn && input.ExpenseDate is { } date && dueOn < date)
        {
            errors.Add(new ExpenseFieldError("DueOn", ExpensesMessages.DueOnBeforeExpenseDate));
        }

        return errors;
    }

    /// <summary>
    /// The two payment dates as stored: Paid keeps the payment date and clears the due date, ToPay the reverse, so the
    /// database check "PAID ⇒ paid_on set, due_on null; TO_PAY ⇒ due_on set, paid_on null" always holds
    /// (editing Ödendi back to Ödenecek clears the payment date, spec 0010, requirement 3).
    /// </summary>
    public static (DateOnly? PaidOn, DateOnly? DueOn) Normalize(PaymentStatus status, DateOnly? paidOn, DateOnly? dueOn) =>
        status == PaymentStatus.Paid ? (paidOn, null) : (null, dueOn);
}
