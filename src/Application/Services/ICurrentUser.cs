using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Services;

/// <summary>
/// The signed-in user, taken only from the validated access token's claims — never from a request
/// body, route or query (docs/architecture.md, Multi-tenancy). All values are null when no user is signed in.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    Guid? OrganizationId { get; }

    Role? Role { get; }

    /// <summary>The user's access version the token was issued with (claim <c>av</c>); a token without it counts as no user (spec 0012, plan R2).</summary>
    int? AccessVersion { get; }
}
