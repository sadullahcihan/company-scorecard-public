using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-10: amounts are summed exactly in decimal; lost and abandoned quotes never enter the won sum.</summary>
[Trait("Category", "Integration")]
public class KarneMoneyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _sent = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _closed = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private async Task<(TestOrganization Organization, HttpClient Client)> StartAsync(string tag, params QuoteSeed[] quotes)
    {
        factory.Clock.SetUtcNow(KarneTestData.KarneNow);
        var organization = await factory.CreateOrganizationAsync(tag);
        await factory.AddQuotesAsync(organization, quotes);
        return (organization, await factory.SignedInAsync(organization.OwnerEmail));
    }

    [Fact]
    public async Task AC10_Decimal_Sum_395000_10_Plus_128500_20_Is_523500_30()
    {
        var (_, client) = await StartAsync(
            "ac10",
            new QuoteSeed(QuoteStatus.Won, 395000.10m, _sent, _closed, 395000.10m),
            new QuoteSeed(QuoteStatus.Won, 128500.20m, _sent, _closed, 128500.20m));

        var won = (await client.GetKarneAsync()).GetProperty("won");

        won.GetProperty("amount").GetDecimal().ShouldBe(523500.30m);
        won.GetProperty("amount").GetRawText().ShouldBe("523500.30"); // a JSON number, exact, not 523500.3000000001
    }

    [Fact]
    public async Task AC10_WonSum_IsNotChangedByLostOrAbandoned()
    {
        var (organization, client) = await StartAsync("ac10b", new QuoteSeed(QuoteStatus.Won, 1000m, _sent, _closed, 1000m));
        var before = (await client.GetKarneAsync("year")).GetProperty("won");

        await factory.AddQuotesAsync(
            organization,
            [
                new QuoteSeed(QuoteStatus.Lost, 777.77m, _sent, _closed),
                new QuoteSeed(QuoteStatus.Lost, 222.23m, _sent, _closed),
                new QuoteSeed(QuoteStatus.Abandoned, 5000m, _sent, _closed),
            ]);
        var after = await client.GetKarneAsync("year");

        after.GetProperty("won").GetRawText().ShouldBe(before.GetRawText());
        after.GetProperty("won").GetProperty("amount").GetDecimal().ShouldBe(1000m);
        after.GetProperty("lost").GetProperty("amount").GetDecimal().ShouldBe(1000m);
        after.GetProperty("abandoned").GetProperty("amount").GetDecimal().ShouldBe(5000m);
        var december = after.GetProperty("year").GetProperty("months").EnumerateArray().Last();
        december.GetProperty("wonAmount").GetDecimal().ShouldBe(1000m);
    }
}
