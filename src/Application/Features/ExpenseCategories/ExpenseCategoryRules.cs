using CompanyScorecard.Application.Features.ExpenseCategories.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.ExpenseCategories;

/// <summary>Validator parts shared by the category commands (spec 0010 requirement 7).</summary>
public static class ExpenseCategoryRules
{
    public const int NameMaxLength = 40;

    /// <summary>Required and at most 40 characters, measured after trimming; null counts as missing.</summary>
    public static IRuleBuilderOptions<T, string?> MustBeACategoryName<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage(ExpenseCategoriesMessages.NameRequired)
            .Must(name => name!.Trim().Length <= NameMaxLength).WithMessage(ExpenseCategoriesMessages.NameTooLong);

    public static IRuleBuilderOptions<T, uint?> MustCarryACategoryVersion<T>(this IRuleBuilder<T, uint?> rule) =>
        rule.Must(version => version is not null).WithMessage(ExpenseCategoriesMessages.VersionRequired);
}
