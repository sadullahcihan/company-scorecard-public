using CompanyScorecard.Application.Features.Auth.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;

/// <summary>
/// Spec 0017, requirement 3: the current password is required; the new one has 10 to 128 characters, is not trimmed (spaces are part of
/// it), differs from the current one and equals the repeat. No composition rule.
/// </summary>
public sealed class ChangeOwnPasswordCommandValidator : AbstractValidator<ChangeOwnPasswordCommand>
{
    public ChangeOwnPasswordCommandValidator()
    {
        RuleFor(c => c.CurrentPassword).NotEmpty().WithMessage(AuthMessages.CurrentPasswordRequired);

        RuleFor(c => c.NewPassword)
            .Cascade(CascadeMode.Stop)
            .Must(p => (p?.Length ?? 0) >= AuthMessages.PasswordMinLength).WithMessage(AuthMessages.PasswordTooShort)
            .Must(p => p!.Length <= AuthMessages.PasswordMaxLength).WithMessage(AuthMessages.PasswordTooLong)
            .Must((command, p) => string.IsNullOrEmpty(command.CurrentPassword) || !string.Equals(p, command.CurrentPassword, StringComparison.Ordinal))
            .WithMessage(AuthMessages.PasswordSameAsCurrent);

        RuleFor(c => c.NewPasswordRepeat)
            .Must((command, repeat) => string.Equals(repeat ?? string.Empty, command.NewPassword ?? string.Empty, StringComparison.Ordinal))
            .WithMessage(AuthMessages.PasswordRepeatDiffers);
    }
}
