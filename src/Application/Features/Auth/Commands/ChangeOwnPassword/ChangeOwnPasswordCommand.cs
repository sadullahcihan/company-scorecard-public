using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Auth.Commands.Login;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;

/// <summary>
/// The signed-in user changes their own password — on Hesabım, or as the forced change of a restricted session (spec 0017, requirements
/// 2–7). It carries no user or organization: both come from the session only (requirement 16). Answers a replacement token for this
/// session (plan R3), because the change makes every earlier token of the user stale.
/// An <c>ITransactionalRequest</c> (plan amendment A-2, revised at review R-4): the credential, flag, access version and event commit or roll
/// back together; the counted failures are written on their own connection outside it. Viewer may make this one write (own account only),
/// so <c>DefaultDenyTests</c> names it on its explicit exception list.
/// </summary>
public sealed record ChangeOwnPasswordCommand(string? CurrentPassword, string? NewPassword, string? NewPasswordRepeat)
    : IRequest<LoggedInResponse>, ISecuredRequest, ITransactionalRequest, IAllowedDuringPasswordChange
{
    public string[] Roles => RoleSets.Readers;

    // The passwords never appear in logs or exception messages.
    public override string ToString() => $"{nameof(ChangeOwnPasswordCommand)} {{ }}";
}
