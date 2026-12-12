using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Scorecard.Queries.GetKarne;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-9: the Karne is read by Owner, Sales, Finance and Viewer — exactly those, no write role set.</summary>
[Trait("Category", "Unit")]
public class KarneAuthorizationTests
{
    [Fact]
    public void KarneRoles_AreReadersOnly()
    {
        var roles = new GetKarneScorecardQuery("quarter").Roles;

        roles.Order(StringComparer.Ordinal).ShouldBe(
            new[] { nameof(Role.Owner), nameof(Role.Sales), nameof(Role.Finance), nameof(Role.Viewer) }.Order(StringComparer.Ordinal));
    }

    /// <summary>AC-9 (spec 0015): Gelir − gider goes to an allow-list; Sales is left out by construction.</summary>
    [Fact]
    public void CashFlowReaders_AreOwnerFinanceViewer() =>
        RoleSets.CashFlowReaders.Order(StringComparer.Ordinal).ShouldBe(
            new[] { nameof(Role.Owner), nameof(Role.Finance), nameof(Role.Viewer) }.Order(StringComparer.Ordinal));
}
