using CompanyScorecard.Application.Features.Auth.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Auth.Commands.Login;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(c => c.Email).NotEmpty().MaximumLength(320);
        RuleFor(c => c.Password).NotEmpty().MaximumLength(AuthMessages.SubmittedPasswordMaxLength);
    }
}
