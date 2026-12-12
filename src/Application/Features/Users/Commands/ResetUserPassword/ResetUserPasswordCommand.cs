using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Constants;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.ResetUserPassword;

/// <summary>
/// An Owner gives another active user a temporary password (spec 0019). <c>Version</c> is the access version the caller read; the organization
/// comes from the token only. The password never appears in <see cref="object.ToString"/> (logs).
/// </summary>
public sealed record ResetUserPasswordCommand(Guid UserId, int? Version, string? TemporaryPassword)
    : IRequest<UsersChangedResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.Owners;

    public override string ToString() => $"{nameof(ResetUserPasswordCommand)} {{ }}";
}

/// <summary>Requirement 3: 10 to 128 characters, not trimmed, no other rule.</summary>
public sealed class ResetUserPasswordCommandValidator : AbstractValidator<ResetUserPasswordCommand>
{
    public ResetUserPasswordCommandValidator()
    {
        RuleFor(c => c.Version).Must(version => version is not null).WithMessage(UsersMessages.VersionRequired);
        RuleFor(c => c.TemporaryPassword)
            .Cascade(CascadeMode.Stop)
            .Must(p => (p?.Length ?? 0) >= UsersMessages.PasswordMinLength).WithMessage(UsersMessages.PasswordTooShort)
            .Must(p => p!.Length <= UsersMessages.PasswordMaxLength).WithMessage(UsersMessages.PasswordTooLong);
    }
}
