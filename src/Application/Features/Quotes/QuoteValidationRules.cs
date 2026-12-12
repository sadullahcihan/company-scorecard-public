using CompanyScorecard.Application.Features.Quotes.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Quotes;

/// <summary>Field rules shared by the quote commands (spec 0006 requirement 2 and the plan's limits).</summary>
public static class QuoteValidationRules
{
    public const decimal MaxAmount = 999_999_999.99m;

    public static IRuleBuilderOptions<T, Guid?> MustBeAnExistingCustomerReference<T>(this IRuleBuilder<T, Guid?> rule) =>
        rule.Must(id => id is { } value && value != Guid.Empty).WithMessage(QuotesMessages.CustomerRequired);

    public static IRuleBuilderOptions<T, string?> MustBeAQuoteTitle<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(title => !string.IsNullOrWhiteSpace(title)).WithMessage(QuotesMessages.TitleRequired)
            .MaximumLength(200).WithMessage(QuotesMessages.TitleTooLong);

    /// <summary>Greater than zero, at most 999.999.999,99, at most two decimals; null means "not a number" (JsonNumber).</summary>
    public static IRuleBuilderOptions<T, decimal?> MustBeAQuoteAmount<T>(this IRuleBuilderInitial<T, decimal?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(amount => amount is not null).WithMessage(QuotesMessages.AmountInvalid)
            .Must(amount => amount > 0m).WithMessage(QuotesMessages.AmountMustBePositive)
            .Must(amount => amount <= MaxAmount).WithMessage(QuotesMessages.AmountTooLarge)
            .Must(amount => decimal.Round(amount!.Value, 2, MidpointRounding.AwayFromZero) == amount).WithMessage(QuotesMessages.AmountTooManyDecimals);

    public static IRuleBuilderOptions<T, DateOnly?> MustHaveAValidity<T>(this IRuleBuilder<T, DateOnly?> rule) =>
        rule.Must(date => date is not null).WithMessage(QuotesMessages.ValidUntilRequired);

    public static IRuleBuilderOptions<T, string?> MustBeAScopeNote<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(2000).WithMessage(QuotesMessages.ScopeNoteTooLong);

    public static IRuleBuilderOptions<T, uint?> MustCarryAVersion<T>(this IRuleBuilder<T, uint?> rule) =>
        rule.Must(version => version is not null).WithMessage(QuotesMessages.VersionRequired);
}
