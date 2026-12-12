using System.Globalization;
using System.Security.Claims;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Security.Extensions;

namespace CompanyScorecard.WebAPI.Security;

/// <summary>
/// The current user from the validated token's claims only. A token missing any of user id,
/// organization, access version or a known role counts as no user at all.
/// </summary>
public sealed class HttpContextCurrentUser : ICurrentUser
{
    public HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var roles = principal.GetRoleClaims();
        if (Guid.TryParse(principal.GetIdClaim(), out var userId)
            && Guid.TryParse(principal.FindFirstValue(ScorecardClaimTypes.OrganizationId), out var organizationId)
            && int.TryParse(principal.FindFirstValue(ScorecardClaimTypes.AccessVersion), NumberStyles.None, CultureInfo.InvariantCulture, out var accessVersion)
            && roles is { Count: 1 }
            && Enum.GetNames<Role>().Contains(roles.Single(), StringComparer.Ordinal))
        {
            UserId = userId;
            OrganizationId = organizationId;
            Role = Enum.Parse<Role>(roles.Single());
            AccessVersion = accessVersion;
            IsAuthenticated = true;
        }
    }

    public bool IsAuthenticated { get; }

    public Guid? UserId { get; }

    public Guid? OrganizationId { get; }

    public Role? Role { get; }

    public int? AccessVersion { get; }
}
