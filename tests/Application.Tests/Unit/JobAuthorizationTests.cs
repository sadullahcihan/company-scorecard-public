using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-15 at the role-list level (the endpoints are proven in the integration tests).</summary>
[Trait("Category", "Unit")]
public class JobAuthorizationTests
{
    [Fact]
    public void JobWriters_AreOwnerAndFinance() =>
        RoleSets.JobWriters.ShouldBe([nameof(Role.Owner), nameof(Role.Finance)], ignoreOrder: true);

    [Fact]
    public void JobWriters_NeverIncludeSalesOrViewer()
    {
        RoleSets.JobWriters.ShouldNotContain(nameof(Role.Sales));
        RoleSets.JobWriters.ShouldNotContain(nameof(Role.Viewer));
    }

    [Fact]
    public void AC15_NoJobWriteRequest_AllowsViewerOrSales()
    {
        var writes = typeof(ApplicationServiceRegistration).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, Namespace: not null }
                && t.Namespace.StartsWith("CompanyScorecard.Application.Features.Jobs", StringComparison.Ordinal)
                && typeof(ITransactionalRequest).IsAssignableFrom(t))
            .ToList();

        writes.ShouldNotBeEmpty(); // guards the reflection: an empty set would make the assertion below vacuous
        foreach (var write in writes)
        {
            var roles = ((ISecuredRequest)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(write)).Roles;
            roles.ShouldBe(RoleSets.JobWriters, ignoreOrder: true, $"{write.Name} must be written by Owner and Finance only.");
        }
    }
}
