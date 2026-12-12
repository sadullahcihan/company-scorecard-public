using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Constants;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.ReactivateUser;

/// <summary>Reactivates a deactivated user (Owner only): same role, same password; a token from before the deactivation stays refused. <c>Version</c> is the access version the caller read.</summary>
public sealed record ReactivateUserCommand(Guid UserId, int? Version)
    : IRequest<UsersChangedResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.Owners;
}

public sealed class ReactivateUserCommandValidator : AbstractValidator<ReactivateUserCommand>
{
    public ReactivateUserCommandValidator() =>
        RuleFor(c => c.Version).Must(version => version is not null).WithMessage(UsersMessages.VersionRequired);
}
