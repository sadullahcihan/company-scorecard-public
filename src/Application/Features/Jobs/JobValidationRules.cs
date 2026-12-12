using CompanyScorecard.Application.Features.Jobs.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Jobs;

/// <summary>Field rules shared by the job commands (spec 0009 requirements 3, 6, 7 and the plan's limits).</summary>
public static class JobValidationRules
{
    public const decimal MaxAmount = 999_999_999.99m;

    /// <summary>Greater than zero, at most 999.999.999,99, at most two decimals; null means "not a number" (JsonNumber).</summary>
    public static IRuleBuilderOptions<T, decimal?> MustBeAJobAmount<T>(this IRuleBuilderInitial<T, decimal?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(amount => amount is not null).WithMessage(JobsMessages.AmountInvalid)
            .Must(amount => amount > 0m).WithMessage(JobsMessages.AmountMustBePositive)
            .Must(amount => amount <= MaxAmount).WithMessage(JobsMessages.AmountTooLarge)
            .Must(amount => decimal.Round(amount!.Value, 2, MidpointRounding.AwayFromZero) == amount).WithMessage(JobsMessages.AmountTooManyDecimals);

    /// <summary>The cancellation reason: required, trimmed 1–200 characters.</summary>
    public static IRuleBuilderOptions<T, string?> MustBeAReason<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(reason => !string.IsNullOrWhiteSpace(reason)).WithMessage(JobsMessages.ReasonRequired)
            .Must(reason => reason!.Trim().Length <= 200).WithMessage(JobsMessages.ReasonTooLong);

    public static IRuleBuilderOptions<T, uint?> MustCarryAVersion<T>(this IRuleBuilder<T, uint?> rule) =>
        rule.Must(version => version is not null).WithMessage(JobsMessages.VersionRequired);
}
