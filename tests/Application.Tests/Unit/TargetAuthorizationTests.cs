using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Targets.Commands.SaveTargetYear;
using CompanyScorecard.Application.Features.Targets.Queries.GetTargetYear;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Pipelines.Transaction;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-12 at the role-list level (the routes are proven in the integration tests).</summary>
[Trait("Category", "Unit")]
public class TargetAuthorizationTests
{
    [Fact]
    public void AC12_TargetReaders_AreOwnerFinanceViewer_NotSales() =>
        RoleSets.TargetReaders.ShouldBe([nameof(Role.Owner), nameof(Role.Finance), nameof(Role.Viewer)]);

    [Fact]
    public void AC12_TargetWriters_AreTheOwnerAlone() =>
        RoleSets.TargetWriters.ShouldBe([nameof(Role.Owner)]);

    [Fact]
    public void AC12_TheRequests_UseThoseLists()
    {
        new GetTargetYearQuery("current").Roles.ShouldBe(RoleSets.TargetReaders);
        new SaveTargetYearCommand(2026, null, []).Roles.ShouldBe(RoleSets.TargetWriters);
    }

    [Fact]
    public void SaveTargetYearCommand_IsTransactional() =>
        typeof(ITransactionalRequest).IsAssignableFrom(typeof(SaveTargetYearCommand)).ShouldBeTrue();
}
