using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Organizations;

/// <summary>The organization profile as Ayarlar shows it; <c>Version</c> is the xmin a save must carry back.</summary>
public sealed record OrganizationSettingsResponse(string Name, int FiscalYearStartMonth, string TimeZone, string Currency, uint Version);

/// <summary>
/// One row of the Kullanıcılar list; nothing but these seven fields ever leaves the API (no hash, salt, token, timestamp or e-mail key).
/// <c>Version</c> is the user's access version, which a role or status change must carry back.
/// </summary>
public sealed record OrganizationUserResponse(Guid Id, string FullName, string Email, Role Role, UserStatus Status, int Version, bool IsCurrentUser);

/// <summary><c>OwnerCount</c> counts active Owners only; <c>Count</c> includes deactivated users.</summary>
public sealed record OrganizationUsersResponse(IReadOnlyList<OrganizationUserResponse> Items, int Count, int OwnerCount, int DeactivatedCount);

/// <summary>What every user write answers: the whole list as the server orders and counts it, and the user the write was about.</summary>
public sealed record UsersChangedResponse(IReadOnlyList<OrganizationUserResponse> Items, int Count, int OwnerCount, int DeactivatedCount, Guid ChangedUserId);
