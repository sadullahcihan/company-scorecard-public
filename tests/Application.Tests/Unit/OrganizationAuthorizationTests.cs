using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Organizations.Commands.UpdateOrganizationSettings;
using CompanyScorecard.Application.Features.Organizations.Queries.GetOrganizationSettings;
using CompanyScorecard.Application.Features.Organizations.Queries.GetOrganizationUsers;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-8 at the role-list level (the routes are proven in the integration tests).</summary>
[Trait("Category", "Unit")]
public class OrganizationAuthorizationTests
{
    [Fact]
    public void Owners_AreTheOwnerAlone() =>
        RoleSets.Owners.ShouldBe([nameof(Role.Owner)]);

    [Fact]
    public void OrganizationRequests_AreOwnerOnly()
    {
        var requests = typeof(ApplicationServiceRegistration).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, Namespace: not null }
                && t.Namespace.StartsWith("CompanyScorecard.Application.Features.Organizations", StringComparison.Ordinal)
                && typeof(ISecuredRequest).IsAssignableFrom(t))
            .ToList();

        requests.ShouldContain(typeof(GetOrganizationSettingsQuery));
        requests.ShouldContain(typeof(GetOrganizationUsersQuery));
        requests.ShouldContain(typeof(UpdateOrganizationSettingsCommand)); // guards the reflection: an empty set would make the loop vacuous
        foreach (var request in requests)
        {
            var roles = ((ISecuredRequest)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(request)).Roles;
            roles.ShouldBe(RoleSets.Owners, $"{request.Name} must be Owner-only (Ayarlar).");
        }
    }

    [Fact]
    public void UpdateOrganizationSettingsCommand_IsTransactional() =>
        typeof(ITransactionalRequest).IsAssignableFrom(typeof(UpdateOrganizationSettingsCommand)).ShouldBeTrue();
}
