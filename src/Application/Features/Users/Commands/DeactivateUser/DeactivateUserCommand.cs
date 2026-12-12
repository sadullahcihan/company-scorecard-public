using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Constants;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.DeactivateUser;

/// <summary>Deactivates a user (Owner only): the account, role and password are kept; the user cannot sign in and every older token ends. <c>Version</c> is the access version the caller read.</summary>
public sealed record DeactivateUserCommand(Guid UserId, int? Version)
    : IRequest<UsersChangedResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.Owners;
}

public sealed class DeactivateUserCommandValidator : AbstractValidator<DeactivateUserCommand>
{
    public DeactivateUserCommandValidator() =>
        RuleFor(c => c.Version).Must(version => version is not null).WithMessage(UsersMessages.VersionRequired);
}
