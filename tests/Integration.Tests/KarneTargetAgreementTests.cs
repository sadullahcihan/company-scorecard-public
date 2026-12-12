using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// AC-2 (spec 0016, plan R6): for every period the Karne band's Tahsil edilen equals the Gelir − gider card's and the sum of that period's months on
/// Hedefler, over the spec 0015 AC-1 data (cancelled collections, 30.09 / 01.10 boundaries, kuruş).
/// </summary>
[Trait("Category", "Integration")]
public class KarneTargetAgreementTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC2_BandEqualsGelirGiderEqualsHedeflerSum()
    {
        var example = await KarneV2TestData.SeedWorkedExampleAsync(factory, "target-agree");
        foreach (var email in new[] { example.Organization.OwnerEmail, example.Organization.FinanceEmail, example.Organization.ViewerEmail })
        {
            var client = await factory.SignedInAsync(email);
            var hedefler = await client.GetTargetsAsync(2026);
            var today = new DateOnly(2026, 12, 9);

            foreach (var (period, firstMonth) in new[] { ("month", today.Month), ("quarter", ((today.Month - 1) / 3 * 3) + 1), ("year", 1) })
            {
                var karne = await client.GetKarneAsync(period);
                var band = karne.TargetOf().Num("collected");
                var gelirGider = karne.GetProperty("cashFlow").Num("collected");
                var months = Enumerable.Range(firstMonth, today.Month - firstMonth + 1).Sum(m => hedefler.MonthOf(m).Num("collected") ?? 0m);

                band.ShouldBe(gelirGider, $"{email} {period}");
                band.ShouldBe(months, $"{email} {period}");
            }

            // The worked example's quarter: 680.000,50 (spec 0015 AC-1).
            (await client.GetKarneAsync("quarter")).TargetOf().Num("collected").ShouldBe(680000.50m, email);
        }
    }
}
