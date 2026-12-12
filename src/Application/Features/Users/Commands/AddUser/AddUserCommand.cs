using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Organizations;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.AddUser;

/// <summary>
/// Adds an active user to the caller's organization (Owner only). <c>Role</c> is read as text so an unknown value is a 400 on the field.
/// The organization comes from the token only. The password and the e-mail never appear in <see cref="object.ToString"/> (logs).
/// </summary>
public sealed record AddUserCommand(string? FullName, string? Email, string? Role, string? Password)
    : IRequest<UsersChangedResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.Owners;

    public override string ToString() => $"{nameof(AddUserCommand)} {{ }}";
}
