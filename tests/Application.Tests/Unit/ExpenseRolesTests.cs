using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-13 at the role-list level (the endpoints are proven in the integration tests).</summary>
[Trait("Category", "Unit")]
public class ExpenseRolesTests
{
    private static readonly string[] _featureNamespaces =
    [
        "CompanyScorecard.Application.Features.Expenses",
        "CompanyScorecard.Application.Features.ExpenseCategories",
    ];

    [Fact]
    public void AC13_ExpenseWriters_AreOwnerAndFinanceOnly()
    {
        RoleSets.ExpenseWriters.ShouldBe([nameof(Role.Owner), nameof(Role.Finance)], ignoreOrder: true);
        RoleSets.ExpenseWriters.ShouldNotContain(nameof(Role.Sales));
        RoleSets.ExpenseWriters.ShouldNotContain(nameof(Role.Viewer));
    }

    [Fact]
    public void AC13_EveryExpenseWriteRequest_IsWrittenByExpenseWritersOnly()
    {
        var writes = RequestsOf(typeof(ITransactionalRequest));

        writes.Count.ShouldBe(7); // 4 expense commands + 3 category commands; also guards the reflection from being vacuous
        foreach (var write in writes)
        {
            RolesOf(write).ShouldBe(RoleSets.ExpenseWriters, ignoreOrder: true, $"{write.Name} must be written by Owner and Finance only.");
        }
    }

    [Fact]
    public void AC13_EveryExpenseReadRequest_IsReadByEveryRole()
    {
        var reads = RequestsOf(typeof(ISecuredRequest)).Except(RequestsOf(typeof(ITransactionalRequest))).ToList();

        reads.Count.ShouldBe(4); // list, by id, jobs, categories
        foreach (var read in reads)
        {
            RolesOf(read).ShouldBe(RoleSets.Readers, ignoreOrder: true, $"{read.Name} is read by every role.");
        }
    }

    [Fact]
    public void AC13_ExpenseWritersAndJobWriters_AreSeparateLists()
    {
        // A change to one list must never widen the other: the arrays are fresh per call.
        RoleSets.ExpenseWriters.ShouldNotBeSameAs(RoleSets.JobWriters);
        RoleSets.ExpenseWriters.ShouldNotBeSameAs(RoleSets.ExpenseWriters);
    }

    private static List<Type> RequestsOf(Type marker) =>
        typeof(ApplicationServiceRegistration).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, Namespace: not null }
                && _featureNamespaces.Any(ns => t.Namespace.StartsWith(ns, StringComparison.Ordinal))
                && marker.IsAssignableFrom(t))
            .ToList();

    private static string[] RolesOf(Type request) =>
        ((ISecuredRequest)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(request)).Roles;
}
