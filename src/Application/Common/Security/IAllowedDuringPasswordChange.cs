namespace CompanyScorecard.Application.Common.Security;

/// <summary>
/// Marks the only requests a restricted session may make before the forced password change (spec 0017, requirement 6, plan R4): reading
/// the user's own identity and changing the password. Every other request of such a session is refused with 403
/// <c>PASSWORD_CHANGE_REQUIRED</c> by <c>AuthorizationBehavior</c>. The allow-list is pinned by <c>RestrictedSessionRulesTests</c>.
/// </summary>
public interface IAllowedDuringPasswordChange
{
}
