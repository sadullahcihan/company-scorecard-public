using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-10 (spec 0015, sensitive: tenant isolation): both cards count only the caller's organization.</summary>
[Trait("Category", "Integration")]
public class KarneV2TenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    /// <summary>A gets the worked example; B gets figures ×1000 of its own in every table (collections, invoices, jobs, expenses).</summary>
    private async Task<(KarneV2Example A, TestOrganization B)> TwoOrganizationsAsync()
    {
        var a = await factory.SeedWorkedExampleAsync("isoV2A");
        var b = await factory.CreateOrganizationAsync("isoV2B");
        var job = await factory.AddJobAsync(b, 5_000_000m);
        await factory.AddInvoiceWithCollectionsAsync(b, job, "FT-B1", 900_000m, Date(2026, 10, 1), 15, false, (Date(2026, 11, 3), 123_456m, false));
        await factory.AddInvoiceWithCollectionsAsync(b, job, "FT-B2", 50_000m, Date(2026, 8, 1), 15);
        await factory.AddExpenseAsync(b, await factory.CategoryIdAsync(b, "Kira"), 777_000m, "2026-11-05", paidOn: "2026-11-06");
        return (a, b);
    }

    private static void ShouldBeFiguresOfA(JsonElement karne)
    {
        karne.CashFlowOf().Money("collected").ShouldBe(680000.50m);
        karne.CashFlowOf().Money("paidExpenses").ShouldBe(360750.50m);
        karne.CashFlowOf().Money("result").ShouldBe(319250.00m);
        karne.OverdueOf().Money("amount").ShouldBe(342000m);
        karne.OverdueOf().GetProperty("invoiceCount").GetInt32().ShouldBe(3);
        karne.OverdueOf().GetProperty("jobCount").GetInt32().ShouldBe(3);
        karne.OverdueOf().GetProperty("oldestDays").GetInt32().ShouldBe(40);
    }

    [Fact]
    public async Task AC10_UserOfA_CountsOnlyA_InBothCards()
    {
        var (a, _) = await TwoOrganizationsAsync();
        var client = await factory.SignedInAsync(a.Organization.OwnerEmail);

        ShouldBeFiguresOfA(await client.GetKarneAsync("quarter"));
    }

    [Fact]
    public async Task AC10_OrganizationIdInQueryOrHeader_IsIgnored()
    {
        var (a, b) = await TwoOrganizationsAsync();
        var client = await factory.SignedInAsync(a.Organization.OwnerEmail);
        client.DefaultRequestHeaders.Add("X-Organization-Id", b.Id.ToString());
        client.DefaultRequestHeaders.Add("OrganizationId", b.Id.ToString());

        var response = await client.GetAsync($"/api/scorecard/karne?period=quarter&organizationId={b.Id}&organization={b.Name}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ShouldBeFiguresOfA(await response.ReadJsonAsync());
    }

    [Fact]
    public async Task AC10_UserOfB_SeesOnlyB()
    {
        var (a, b) = await TwoOrganizationsAsync();
        var viewerOfB = await factory.SignedInAsync(b.ViewerEmail);

        var karne = await viewerOfB.GetKarneAsync("quarter");

        karne.CashFlowOf().Money("collected").ShouldBe(123_456m);
        karne.CashFlowOf().Money("paidExpenses").ShouldBe(777_000m);
        karne.CashFlowOf().Money("result").ShouldBe(-653_544m);
        karne.OverdueOf().Money("amount").ShouldBe(776_544m + 50_000m);
        karne.OverdueOf().GetProperty("invoiceCount").GetInt32().ShouldBe(2);
        karne.OverdueOf().GetProperty("jobCount").GetInt32().ShouldBe(1);

        // A's own call is unchanged by B's data.
        ShouldBeFiguresOfA(await (await factory.SignedInAsync(a.Organization.OwnerEmail)).GetKarneAsync("quarter"));
    }
}
