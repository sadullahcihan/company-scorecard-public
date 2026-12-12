using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-11 (spec 0016, sensitive: money): exact decimal sums, whole-lira targets, rounding half away from zero.</summary>
[Trait("Category", "Integration")]
public class TargetMoneyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC11_ExactDecimal_AndTwelveMaxTargets_11999999988()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("money-max");
        var job = await factory.AddJobAsync(organization, 1_000_000m);
        await factory.AddCollectionsAsync(organization, job, "T-M", (Date(2026, 3, 5), 0.10m, false), (Date(2026, 3, 6), 0.20m, false));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var saved = await owner.PutTargetsOkAsync(2026, null, Enumerable.Repeat<decimal?>(999_999_999m, 12).ToArray());

        saved.GetProperty("totals").Num("target").ShouldBe(11_999_999_988m);
        saved.MonthOf(3).Num("collected").ShouldBe(0.30m);
        saved.MonthOf(3).Int("percent").ShouldBe(0);
        saved.QuarterOf(1).Num("collected").ShouldBe(0.30m);
    }

    [Fact]
    public async Task AC11_PercentRoundsHalvesAwayFromZero()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("money-round");
        var job = await factory.AddJobAsync(organization, 1_000_000m);
        await factory.AddCollectionsAsync(organization, job, "T-R", (Date(2026, 1, 5), 1m, false), (Date(2026, 2, 5), 1m, false), (Date(2026, 3, 5), 1m, false));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var amounts = new decimal?[12];
        amounts[0] = 8;
        amounts[1] = 200;
        amounts[2] = 201;

        var saved = await owner.PutTargetsOkAsync(2026, null, amounts);

        saved.MonthOf(1).Int("percent").ShouldBe(13);
        saved.MonthOf(2).Int("percent").ShouldBe(1);
        saved.MonthOf(3).Int("percent").ShouldBe(0);
    }
}
