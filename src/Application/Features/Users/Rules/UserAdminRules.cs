using System.Diagnostics.CodeAnalysis;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Users.Constants;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Rules;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;

namespace CompanyScorecard.Application.Features.Users.Rules;

/// <summary>
/// The rules of a role, deactivation or reactivation, in the spec's order: staleness (409) → not found (404) → a deactivated user's role (400)
/// → no-op (200, no write) → last active Owner (400). Nothing runs on data read before the version check (T-16).
/// </summary>
public class UserAdminRules(ICurrentUser currentUser, IUserRepository userRepository, IUserAdminLock adminLock) : BaseBusinessRules
{
    /// <summary>
    /// First the organization's lock (plan R4), then the actor again — still an active user on the token's access version, else the session has
    /// ended (401) — and only then the target, so the second of two parallel changes reads the first one's committed result. The target is
    /// read through the tenant filter: a user of another organization is the same 404 as an unknown id.
    /// </summary>
    public async Task<User> LoadTargetAsync(Guid userId, int version, CancellationToken cancellationToken)
    {
        if (currentUser is not { OrganizationId: { } organizationId, UserId: { } actorId, AccessVersion: { } tokenVersion })
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        await adminLock.AcquireAsync(organizationId, cancellationToken);

        var actor = await userRepository.GetSessionStateAsync(actorId, cancellationToken);
        if (actor is not { Status: UserStatus.Active } || actor.AccessVersion != tokenVersion)
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        var target = await userRepository.GetForUpdateAsync(userId, cancellationToken);
        UserShouldExist(target);
        UserShouldBeAtVersion(target, version);
        return target;
    }

    public void UserShouldExist([NotNull] User? user)
    {
        if (user is null)
        {
            throw new NotFoundException(UsersMessages.UserNotFound);
        }
    }

    /// <summary>The version the caller read is still the user's; checked before every other rule, also when the request would be a no-op.</summary>
    public void UserShouldBeAtVersion(User user, int version)
    {
        if (user.AccessVersion != version)
        {
            throw new ConcurrencyConflictException(UsersMessages.ConcurrencyConflict);
        }
    }

    /// <summary>Spec 0019, requirement 6: the caller's own account and a deactivated user are refused (400), after the staleness check.</summary>
    public void PasswordShouldBeResettable(User user)
    {
        if (user.Status != UserStatus.Active || user.Id == currentUser.UserId)
        {
            throw new BusinessException(UsersMessages.PasswordNotResettable);
        }
    }

    public void DeactivatedUserRoleShouldNotChange(User user)
    {
        if (user.Status != UserStatus.Active)
        {
            throw new BusinessException(UsersMessages.DeactivatedRole);
        }
    }

    /// <summary>
    /// Called only when the change would take an active Owner out of the Owner set (role change away from Owner, deactivation). Counts the active
    /// Owners now, under the organization's lock: with one, that one is the user being changed.
    /// </summary>
    public async Task AnActiveOwnerShouldRemainAsync(CancellationToken cancellationToken)
    {
        if (await userRepository.CountActiveOwnersAsync(cancellationToken) <= 1)
        {
            throw new BusinessException(UsersMessages.LastOwner);
        }
    }
}
