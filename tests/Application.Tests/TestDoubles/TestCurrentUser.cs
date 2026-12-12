using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Tests.TestDoubles;

public sealed class TestCurrentUser : ICurrentUser
{
    public static TestCurrentUser Anonymous => new(null, null, null);

    public TestCurrentUser(Guid? organizationId, Role? role, Guid? userId = null, int accessVersion = 1)
    {
        AccessVersion = organizationId is null ? null : accessVersion;
        OrganizationId = organizationId;
        Role = role;
        UserId = organizationId is null ? null : userId ?? Guid.NewGuid();
    }

    public bool IsAuthenticated => OrganizationId is not null && Role is not null;

    public Guid? UserId { get; }

    public Guid? OrganizationId { get; }

    public Role? Role { get; }

    public int? AccessVersion { get; }
}
