using CompanyScorecard.Application.Features.Users.Constants;
using CompanyScorecard.Domain.Enums;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Users.Commands.AddUser;

public sealed class AddUserCommandValidator : AbstractValidator<AddUserCommand>
{
    public AddUserCommandValidator()
    {
        RuleFor(c => c.FullName)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage(UsersMessages.NameRequired)
            .Must(name => string.IsNullOrWhiteSpace(name) || name.Trim().Length <= UsersMessages.NameMaxLength).WithMessage(UsersMessages.NameTooLong);

        RuleFor(c => c.Email)
            .Must(email => !string.IsNullOrWhiteSpace(email) && HasValidShape(email.Trim())).WithMessage(UsersMessages.EmailInvalid)
            .Must(email => string.IsNullOrWhiteSpace(email) || !HasValidShape(email.Trim()) || email.Trim().Length <= UsersMessages.EmailMaxLength)
            .WithMessage(UsersMessages.EmailTooLong);

        RuleFor(c => c.Role)
            .Must(role => IsKnownRole(role)).WithMessage(UsersMessages.RoleRequired);

        RuleFor(c => c.Password)
            .Must(password => password is not null && password.Length >= UsersMessages.PasswordMinLength).WithMessage(UsersMessages.PasswordTooShort)
            .Must(password => password is null || password.Length <= UsersMessages.PasswordMaxLength).WithMessage(UsersMessages.PasswordTooLong);
    }

    /// <summary>One of the four role names exactly (the wire format); anything else, including a number or another letter case, is not a role.</summary>
    public static bool IsKnownRole(string? role) => role is not null && Enum.GetNames<Role>().Contains(role, StringComparer.Ordinal);

    /// <summary>One "@", a non-empty local part, a domain with a dot that neither starts nor ends with one, and no white space. Mirrored by the page (<c>emailShape.ts</c>).</summary>
    public static bool HasValidShape(string email)
    {
        if (email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var at = email.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || at != email.LastIndexOf('@'))
        {
            return false;
        }

        var domain = email[(at + 1)..];
        return domain.Contains('.', StringComparison.Ordinal) && !domain.StartsWith('.') && !domain.EndsWith('.');
    }
}
