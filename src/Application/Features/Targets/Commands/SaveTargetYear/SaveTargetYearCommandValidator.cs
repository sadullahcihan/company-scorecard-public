using CompanyScorecard.Application.Features.Targets.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Targets.Commands.SaveTargetYear;

/// <summary>
/// The server side of the Requirement 5 rules, on numbers (the page parses the typed text, T-4): twelve distinct months, each amount absent,
/// or a whole number from 0 to 999.999.999. A failure names <c>Months[i].Amount</c>; the whole save is refused.
/// </summary>
public sealed class SaveTargetYearCommandValidator : AbstractValidator<SaveTargetYearCommand>
{
    public SaveTargetYearCommandValidator()
    {
        RuleFor(c => c.Months)
            .Must(months => months is not null && months.Count == 12 && months.Select(m => m.Month).Order().SequenceEqual(Enumerable.Range(1, 12)))
            .WithMessage(TargetsMessages.MonthsInvalid);

        RuleForEach(c => c.Months).ChildRules(month =>
        {
            month.RuleFor(m => m.Amount).Cascade(CascadeMode.Stop)
                .Must(amount => amount is not { } value || value >= 0m).WithMessage(TargetsMessages.AmountNegative)
                .Must(amount => amount is not { } value || value < 0m || decimal.Truncate(value) == value).WithMessage(TargetsMessages.AmountFraction)
                .Must(amount => amount is not { } value || value < 0m || value <= TargetsMessages.MaxAmount).WithMessage(TargetsMessages.AmountTooLarge);
        });
    }
}
