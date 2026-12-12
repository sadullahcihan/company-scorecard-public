using CompanyScorecard.Application.Features.Expenses.Constants;
using FluentValidation;
using FluentValidation.Results;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>Validator parts shared by the expense commands.</summary>
public static class ExpenseCommandRules
{
    /// <summary>
    /// Runs <see cref="ExpenseInputValidator"/> on the fields of a write and reports each failure under the field's own name
    /// (<c>Amount</c>, <c>ExpenseDate</c>, …), not under the command's property path.
    /// </summary>
    public static IRuleBuilderOptionsConditions<T, ExpenseInput> MustBeAValidExpense<T>(this IRuleBuilder<T, ExpenseInput> rule) =>
        rule.Custom((input, context) =>
        {
            foreach (var failure in new ExpenseInputValidator().Validate(input).Errors)
            {
                context.AddFailure(new ValidationFailure(failure.PropertyName, failure.ErrorMessage));
            }
        });

    public static IRuleBuilderOptions<T, uint?> MustCarryAnExpenseVersion<T>(this IRuleBuilder<T, uint?> rule) =>
        rule.Must(version => version is not null).WithMessage(ExpensesMessages.VersionRequired);

    /// <summary>The text as stored: trimmed, and null when nothing is left.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
