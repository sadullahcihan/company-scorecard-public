using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Services;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Pipelines;

/// <summary>
/// First pipeline step, applied to every request. Default deny: a request runs only if it is an
/// <see cref="IAnonymousRequest"/> or declares a non-empty <see cref="ISecuredRequest.Roles"/> list
/// containing the caller's role (from the token). Replaces the Core 2.0 behavior, which skips
/// requests without <see cref="ISecuredRequest"/>, lets an empty role list through and admits an
/// "Admin" role this product does not have.
/// </summary>
public sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUser currentUser, ISessionValidator sessionValidator) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is IAnonymousRequest)
        {
            return await next(cancellationToken);
        }

        if (request is not ISecuredRequest { Roles: { Length: > 0 } roles })
        {
            throw new AuthorizationException(SecurityMessages.NotAuthorized);
        }

        if (!currentUser.IsAuthenticated || currentUser.Role is not { } role || currentUser.OrganizationId is null)
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        // Spec 0012, requirement 8: the token must still match the user's row (found in the token's organization, active, same
        // access version). It runs before the role check, so a token made stale by a role change is 401, never 403.
        var session = await sessionValidator.CheckAsync(cancellationToken);
        if (session == SessionCheck.Ended)
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        // Spec 0017, requirement 6: until the initial password is replaced, only the allow-listed requests run (plan R4).
        if (session == SessionCheck.PasswordChangeRequired && request is not IAllowedDuringPasswordChange)
        {
            throw new PasswordChangeRequiredException(SecurityMessages.PasswordChangeRequired);
        }

        if (!roles.Contains(role.ToString(), StringComparer.Ordinal))
        {
            throw new AuthorizationException(SecurityMessages.NotAuthorized);
        }

        return await next(cancellationToken);
    }
}
