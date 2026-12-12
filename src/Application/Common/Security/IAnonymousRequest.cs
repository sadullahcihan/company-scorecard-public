namespace CompanyScorecard.Application.Common.Security;

/// <summary>
/// Explicit opt-out of authorization for a request that must run before anyone is signed in
/// (sign-in itself). Every other request declares its roles with <c>ISecuredRequest</c> or is refused
/// (default deny, docs/security.md). The allowed set is pinned by a unit test.
/// </summary>
public interface IAnonymousRequest
{
}
