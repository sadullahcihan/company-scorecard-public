using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Commands.AddUser;
using CompanyScorecard.Application.Features.Users.Constants;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.ChangeUserRole;

/// <summary>Changes an active user's role (Owner only). <c>Version</c> is the access version the caller read; the organization comes from the token only.</summary>
public sealed record ChangeUserRoleCommand(Guid UserId, string? Role, int? Version)
    : IRequest<UsersChangedResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.Owners;
}

public sealed class ChangeUserRoleCommandValidator : AbstractValidator<ChangeUserRoleCommand>
{
    public ChangeUserRoleCommandValidator()
    {
        RuleFor(c => c.Role).Must(AddUserCommandValidator.IsKnownRole).WithMessage(UsersMessages.RoleRequired);
        RuleFor(c => c.Version).Must(version => version is not null).WithMessage(UsersMessages.VersionRequired);
    }
}
