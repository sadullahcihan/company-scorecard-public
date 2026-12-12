using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-9 (spec 0015, sensitive: authorization): Gelir − gider only for Owner, Finance and Viewer; Sales gets its own jobs' overdue and no cash-flow value.</summary>
[Trait("Category", "Integration")]
public class KarneV2AuthorizationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    public static TheoryData<string> WholeOrganizationRoles() => new("Owner", "Finance", "Viewer");

    [Theory]
    [MemberData(nameof(WholeOrganizationRoles))]
    public async Task AC9_OwnerFinanceViewer_GetBothCardsWholeOrganization(string role)
    {
        var example = await factory.SeedWorkedExampleAsync("auth-" + role.ToLowerInvariant());
        var email = role switch
        {
            "Owner" => example.Organization.OwnerEmail,
            "Finance" => example.Organization.FinanceEmail,
            _ => example.Organization.ViewerEmail,
        };
        var client = await factory.SignedInAsync(email);

        var karne = await client.GetKarneAsync("quarter");

        karne.CashFlowOf().Money("collected").ShouldBe(680000.50m);
        karne.CashFlowOf().Money("paidExpenses").ShouldBe(360750.50m);
        karne.CashFlowOf().Money("result").ShouldBe(319250.00m);
        karne.OverdueOf().Money("amount").ShouldBe(342000m);
        karne.OverdueOf().GetProperty("scope").GetString().ShouldBe("ORGANIZATION");
    }

    [Fact]
    public async Task AC9_Sales_OverdueIsOwnJobsOnly()
    {
        var example = await factory.SeedWorkedExampleAsync("auth-sales");
        var sales = await factory.SignedInAsync(example.Organization.SalesEmail);

        var overdue = (await sales.GetKarneAsync("quarter")).OverdueOf();

        overdue.Money("amount").ShouldBe(180000m);
        overdue.GetProperty("invoiceCount").GetInt32().ShouldBe(1);
        overdue.GetProperty("jobCount").GetInt32().ShouldBe(1);
        overdue.GetProperty("oldestDays").GetInt32().ShouldBe(20);
        overdue.GetProperty("scope").GetString().ShouldBe("OWN_JOBS");
    }

    [Fact]
    public async Task AC9_Sales_ResponseCarriesNoCashFlowValues()
    {
        var example = await factory.SeedWorkedExampleAsync("auth-sales-raw");
        var sales = await factory.SignedInAsync(example.Organization.SalesEmail);

        var response = await sales.GetAsync("/api/scorecard/karne?period=quarter", Ct);
        var raw = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(raw);
        var root = json.RootElement;
        (!root.TryGetProperty("cashFlow", out var cashFlow) || cashFlow.ValueKind == JsonValueKind.Null).ShouldBeTrue(raw);
        raw.ShouldNotContain("collected");
        raw.ShouldNotContain("paidExpenses");
        raw.ShouldNotContain("\"result\"");
        raw.ShouldNotContain("680000");
        raw.ShouldNotContain("360750");
    }

    [Fact]
    public async Task AC9_NoSession_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/scorecard/karne?period=quarter", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }
}
