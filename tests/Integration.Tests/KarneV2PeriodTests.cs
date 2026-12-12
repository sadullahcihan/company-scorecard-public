using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-12 (spec 0015, period part): the period moves Gelir − gider only; the stored fiscal-year start changes nothing.</summary>
[Trait("Category", "Integration")]
public class KarneV2PeriodTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC12_PeriodChangesCashFlowOnly()
    {
        var example = await factory.SeedWorkedExampleAsync("per-cash");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);

        var month = await owner.GetKarneAsync("month");
        var quarter = await owner.GetKarneAsync("quarter");
        var year = await owner.GetKarneAsync("year");

        // December: only the 30000 collected on 02.12; no payment in December.
        month.CashFlowOf().Money("collected").ShouldBe(30000m);
        month.CashFlowOf().Money("paidExpenses").ShouldBe(0m);
        quarter.CashFlowOf().Money("collected").ShouldBe(680000.50m);
        quarter.CashFlowOf().Money("paidExpenses").ShouldBe(360750.50m);
        // The year adds the previous quarter's 75000 collected and 7777 paid on 30.09.
        year.CashFlowOf().Money("collected").ShouldBe(755000.50m);
        year.CashFlowOf().Money("paidExpenses").ShouldBe(368527.50m);

        // Geciken tahsilat is today's state for every period.
        new[] { month, quarter, year }.Select(k => k.OverdueOf().GetRawText()).Distinct().Count().ShouldBe(1);
    }

    [Fact]
    public async Task AC12_FiscalYearStartChange_LeavesEveryFigure()
    {
        var example = await factory.SeedWorkedExampleAsync("per-fiscal");
        var owner = await factory.SignedInAsync(example.Organization.OwnerEmail);
        var before = new List<string>();
        foreach (var period in new[] { "month", "quarter", "year" })
        {
            before.Add((await owner.GetKarneAsync(period)).GetRawText());
        }

        var settings = await owner.GetSettingsAsync();
        var response = await owner.PutSettingsAsync(settings.GetProperty("name").GetString(), 4, settings.VersionOfSettings());
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));

        var after = new List<string>();
        foreach (var period in new[] { "month", "quarter", "year" })
        {
            after.Add((await owner.GetKarneAsync(period)).GetRawText());
        }

        after.ShouldBe(before);
    }
}
