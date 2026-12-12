using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-12 (spec 0016, sensitive: authorization): Owner writes; Finance and Viewer read; Sales has neither.</summary>
[Trait("Category", "Integration")]
public class TargetAuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC12_Read_OwnerFinanceViewer_SalesForbidden()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("auth-read");
        foreach (var (email, canEdit) in new[] { (organization.OwnerEmail, true), (organization.FinanceEmail, false), (organization.ViewerEmail, false) })
        {
            var client = await factory.SignedInAsync(email);
            var year = await client.GetTargetsAsync(2026);
            year.GetProperty("canEdit").GetBoolean().ShouldBe(canEdit, email);
            year.GetProperty("totals").Num("target").ShouldBe(2670000m);
        }

        var sales = await factory.SignedInAsync(organization.SalesEmail);
        (await sales.GetAsync("/api/targets?year=2026", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AC12_Save_FinanceViewerSales_403_NothingWritten()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("auth-save");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var version = (await owner.GetTargetsAsync(2026)).VersionOrNull();
        var events = (await factory.TargetEventsAsync(organization)).Count;
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[0] = 1;

        foreach (var email in new[] { organization.FinanceEmail, organization.ViewerEmail, organization.SalesEmail })
        {
            var client = await factory.SignedInAsync(email);
            (await client.PutTargetsAsync(2026, version, amounts)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, email);
        }

        (await owner.GetTargetsAsync(2026)).MonthOf(1).Num("target").ShouldBe(180000m);
        (await factory.TargetEventsAsync(organization)).Count.ShouldBe(events);
    }

    [Fact]
    public async Task AC12_NoSession_401()
    {
        var client = factory.CreateClient();

        (await client.GetAsync("/api/targets?year=2026", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PutTargetsAsync(2026, null, new decimal?[12])).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
