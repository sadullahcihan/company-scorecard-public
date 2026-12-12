using System.Globalization;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-1, AC-2, AC-4, AC-7: the open card, the aging split, the win rate and the one-request contract. Each test makes its own organization.</summary>
[Trait("Category", "Integration")]
public class KarneAggregateTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateOnly _today = new(2026, 12, 7);

    private static DateTimeOffset Local(DateOnly date, string time = "12:00:00") =>
        new(date.ToDateTime(TimeOnly.Parse(time, CultureInfo.InvariantCulture), DateTimeKind.Unspecified), TimeSpan.FromHours(3));

    private async Task<(TestOrganization Organization, HttpClient Client)> StartAsync(string tag, params QuoteSeed[] quotes)
    {
        factory.Clock.SetUtcNow(KarneTestData.KarneNow);
        var organization = await factory.CreateOrganizationAsync(tag);
        await factory.AddQuotesAsync(organization, quotes);
        return (organization, await factory.SignedInAsync(organization.OwnerEmail));
    }

    [Fact]
    public async Task AC1_OpenCard_CountsSentAndRevisedSentOnly_AtCurrentAmount()
    {
        var sent = Local(_today.AddDays(-5));
        var closed = Local(_today.AddDays(-2));
        var (_, client) = await StartAsync(
            "ac1",
            new QuoteSeed(QuoteStatus.Draft, 1000m),
            new QuoteSeed(QuoteStatus.Sent, 200.50m, SentAt: sent),
            new QuoteSeed(QuoteStatus.RevisedSent, 300m, SentAt: sent),
            new QuoteSeed(QuoteStatus.Won, 400m, SentAt: sent, ClosedAt: closed, ContractAmount: 400m),
            new QuoteSeed(QuoteStatus.Lost, 500m, SentAt: sent, ClosedAt: closed),
            new QuoteSeed(QuoteStatus.Abandoned, 600m, SentAt: sent, ClosedAt: closed));

        var karne = await client.GetKarneAsync();

        var open = karne.GetProperty("open");
        open.GetProperty("count").GetInt32().ShouldBe(2);
        open.GetProperty("amount").GetDecimal().ShouldBe(500.50m);
        karne.GetProperty("quoteCount").GetInt32().ShouldBe(6);
    }

    [Fact]
    public async Task AC1_OpenCard_IsTheSameForMonthQuarterYear()
    {
        var (_, client) = await StartAsync(
            "ac1p",
            new QuoteSeed(QuoteStatus.Sent, 250m, SentAt: Local(_today.AddDays(-3))),
            new QuoteSeed(QuoteStatus.RevisedSent, 125.25m, SentAt: Local(_today.AddDays(-40))),
            new QuoteSeed(QuoteStatus.Won, 90m, SentAt: Local(_today.AddDays(-50)), ClosedAt: Local(_today.AddDays(-1)), ContractAmount: 90m));

        var month = await client.GetKarneAsync("month");
        var quarter = await client.GetKarneAsync("quarter");
        var year = await client.GetKarneAsync("year");

        month.GetProperty("open").GetRawText().ShouldBe(quarter.GetProperty("open").GetRawText());
        year.GetProperty("open").GetRawText().ShouldBe(quarter.GetProperty("open").GetRawText());
        quarter.GetProperty("open").GetProperty("count").GetInt32().ShouldBe(2);
        quarter.GetProperty("open").GetProperty("amount").GetDecimal().ShouldBe(375.25m);
    }

    // The sending instant is the given local time of the day that is `ageDays` before local today (7 Dec 2026).
    [Theory]
    [InlineData(0, "00:00:00", "0-30")]
    [InlineData(30, "00:00:00", "0-30")]
    [InlineData(30, "23:59:59", "0-30")]
    [InlineData(31, "00:00:00", "31-60")]
    [InlineData(31, "23:59:59", "31-60")]
    [InlineData(60, "00:00:00", "31-60")]
    [InlineData(60, "23:59:59", "31-60")]
    [InlineData(61, "00:00:00", "61+")]
    [InlineData(61, "23:59:59", "61+")]
    [InlineData(200, "12:00:00", "61+")]
    public async Task AC2_AgeBuckets_30Is0to30_31And60Are31to60_61Is61Plus(int ageDays, string localTime, string expectedBucket)
    {
        var (_, client) = await StartAsync("ac2", new QuoteSeed(QuoteStatus.Sent, 100m, SentAt: Local(_today.AddDays(-ageDays), localTime)));

        var aging = (await client.GetKarneAsync()).GetProperty("open").GetProperty("aging").EnumerateArray().ToList();

        aging.Select(b => b.GetProperty("bucket").GetString()).ShouldBe(["0-30", "31-60", "61+"]);
        foreach (var bucket in aging)
        {
            var isExpected = bucket.GetProperty("bucket").GetString() == expectedBucket;
            bucket.GetProperty("count").GetInt32().ShouldBe(isExpected ? 1 : 0);
            bucket.GetProperty("amount").GetDecimal().ShouldBe(isExpected ? 100m : 0m);
        }
    }

    [Fact]
    public async Task AC2_ExpiredCount_ValidThroughTodayIsNotExpired()
    {
        var sent = Local(_today.AddDays(-10));
        var (_, client) = await StartAsync(
            "ac2e",
            new QuoteSeed(QuoteStatus.Sent, 100m, SentAt: sent, ValidUntil: _today),
            new QuoteSeed(QuoteStatus.Sent, 200m, SentAt: sent, ValidUntil: _today.AddDays(-1)),
            new QuoteSeed(QuoteStatus.RevisedSent, 300m, SentAt: Local(_today.AddDays(-45)), ValidUntil: _today.AddDays(-20)),
            new QuoteSeed(QuoteStatus.RevisedSent, 400m, SentAt: Local(_today.AddDays(-70)), ValidUntil: _today.AddDays(1)),
            new QuoteSeed(QuoteStatus.Won, 999m, SentAt: sent, ClosedAt: Local(_today.AddDays(-1)), ContractAmount: 999m, ValidUntil: _today.AddDays(-30)));

        var open = (await client.GetKarneAsync()).GetProperty("open");

        open.GetProperty("expiredCount").GetInt32().ShouldBe(2);
        open.GetProperty("count").GetInt32().ShouldBe(4);

        // The three buckets add up to the card.
        var aging = open.GetProperty("aging").EnumerateArray().ToList();
        aging.Sum(b => b.GetProperty("count").GetInt32()).ShouldBe(open.GetProperty("count").GetInt32());
        aging.Sum(b => b.GetProperty("amount").GetDecimal()).ShouldBe(open.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task AC4_AbandonedQuotesDoNotChangeWinRate()
    {
        var closed = Local(_today.AddDays(-3));
        var sent = Local(_today.AddDays(-20));
        var (organization, client) = await StartAsync(
            "ac4",
            new QuoteSeed(QuoteStatus.Won, 100m, SentAt: sent, ClosedAt: closed, ContractAmount: 100m),
            new QuoteSeed(QuoteStatus.Won, 100m, SentAt: sent, ClosedAt: closed, ContractAmount: 100m),
            new QuoteSeed(QuoteStatus.Won, 100m, SentAt: sent, ClosedAt: closed, ContractAmount: 100m),
            new QuoteSeed(QuoteStatus.Won, 100m, SentAt: sent, ClosedAt: closed, ContractAmount: 100m),
            new QuoteSeed(QuoteStatus.Lost, 100m, SentAt: sent, ClosedAt: closed),
            new QuoteSeed(QuoteStatus.Lost, 100m, SentAt: sent, ClosedAt: closed),
            new QuoteSeed(QuoteStatus.Lost, 100m, SentAt: sent, ClosedAt: closed));

        (await client.GetKarneAsync()).GetProperty("winRatePercent").GetInt32().ShouldBe(57);

        await factory.AddQuotesAsync(
            organization,
            [new QuoteSeed(QuoteStatus.Abandoned, 100m, SentAt: sent, ClosedAt: closed), new QuoteSeed(QuoteStatus.Abandoned, 100m, SentAt: sent, ClosedAt: closed)]);

        var after = await client.GetKarneAsync();
        after.GetProperty("winRatePercent").GetInt32().ShouldBe(57);
        after.GetProperty("abandoned").GetProperty("count").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AC4_NoWonOrLost_WinRateIsNull()
    {
        var (_, client) = await StartAsync("ac4n", new QuoteSeed(QuoteStatus.Abandoned, 100m, SentAt: Local(_today.AddDays(-9)), ClosedAt: Local(_today.AddDays(-3))));

        var karne = await client.GetKarneAsync();

        karne.GetProperty("winRatePercent").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        karne.GetProperty("won").GetProperty("count").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC7_OneRequest_ReturnsEveryFigure()
    {
        var (_, client) = await StartAsync(
            "ac7",
            new QuoteSeed(QuoteStatus.Sent, 100m, SentAt: Local(_today.AddDays(-5))),
            new QuoteSeed(QuoteStatus.Won, 700m, SentAt: Local(_today.AddDays(-30)), ClosedAt: Local(_today.AddDays(-2)), ContractAmount: 700m),
            new QuoteSeed(QuoteStatus.Lost, 300m, SentAt: Local(_today.AddDays(-30)), ClosedAt: Local(_today.AddDays(-2))));

        var karne = await client.GetKarneAsync();

        var period = karne.GetProperty("period");
        period.GetProperty("key").GetString().ShouldBe("quarter");
        period.GetProperty("label").GetString().ShouldBe("2026 4. çeyrek");
        period.GetProperty("from").GetString().ShouldBe("2026-10-01");
        period.GetProperty("to").GetString().ShouldBe("2026-12-31");
        karne.GetProperty("quoteCount").GetInt32().ShouldBe(3);
        karne.GetProperty("open").GetProperty("aging").GetArrayLength().ShouldBe(3);
        karne.GetProperty("won").GetProperty("amount").GetDecimal().ShouldBe(700m);
        karne.GetProperty("lost").GetProperty("amount").GetDecimal().ShouldBe(300m);
        karne.GetProperty("abandoned").GetProperty("count").GetInt32().ShouldBe(0);
        karne.GetProperty("winRatePercent").GetInt32().ShouldBe(50);
        var year = karne.GetProperty("year");
        year.GetProperty("year").GetInt32().ShouldBe(2026);
        year.GetProperty("wonCount").GetInt32().ShouldBe(1);
        year.GetProperty("months").GetArrayLength().ShouldBe(12);
    }
}
