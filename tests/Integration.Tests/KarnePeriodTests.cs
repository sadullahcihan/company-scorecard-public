using System.Globalization;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-3, AC-5, AC-6: which quotes belong to a period (Europe/Istanbul midnights) and the twelve months.</summary>
[Trait("Category", "Integration")]
public class KarnePeriodTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _sent = Utc("2026-06-01T09:00:00Z");

    private static DateTimeOffset Utc(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);

    private static QuoteSeed Won(string closedUtc, decimal contract, decimal? amount = null) =>
        new(QuoteStatus.Won, amount ?? contract, _sent, Utc(closedUtc), contract);

    private async Task<(TestOrganization Organization, HttpClient Client)> StartAsync(string tag, string nowUtc, params QuoteSeed[] quotes)
    {
        factory.Clock.SetUtcNow(Utc(nowUtc));
        var organization = await factory.CreateOrganizationAsync(tag);
        await factory.AddQuotesAsync(organization, quotes);
        return (organization, await factory.SignedInAsync(organization.OwnerEmail));
    }

    [Fact]
    public async Task AC3_ClosedInPeriod_UsesContractForWonAndCurrentAmountForLostAbandoned()
    {
        var closed = Utc("2026-11-10T09:00:00Z");
        var (_, client) = await StartAsync(
            "ac3",
            "2026-12-07T09:00:00Z",
            Won("2026-11-10T09:00:00Z", contract: 395000.10m, amount: 410000m),
            new QuoteSeed(QuoteStatus.Lost, 128500.20m, _sent, closed),
            new QuoteSeed(QuoteStatus.Lost, 1000m, _sent, closed),
            new QuoteSeed(QuoteStatus.Abandoned, 77.77m, _sent, closed),
            Won("2026-08-10T09:00:00Z", 5000m), // third quarter: not in Q4
            new QuoteSeed(QuoteStatus.Lost, 9999m, _sent, Utc("2026-08-10T09:00:00Z")));

        var quarter = await client.GetKarneAsync("quarter");

        quarter.GetProperty("won").GetProperty("count").GetInt32().ShouldBe(1);
        quarter.GetProperty("won").GetProperty("amount").GetDecimal().ShouldBe(395000.10m);
        quarter.GetProperty("lost").GetProperty("count").GetInt32().ShouldBe(2);
        quarter.GetProperty("lost").GetProperty("amount").GetDecimal().ShouldBe(129500.20m);
        quarter.GetProperty("abandoned").GetProperty("count").GetInt32().ShouldBe(1);
        quarter.GetProperty("abandoned").GetProperty("amount").GetDecimal().ShouldBe(77.77m);

        var year = await client.GetKarneAsync("year");
        year.GetProperty("won").GetProperty("count").GetInt32().ShouldBe(2);
        year.GetProperty("won").GetProperty("amount").GetDecimal().ShouldBe(400000.10m);
        year.GetProperty("lost").GetProperty("count").GetInt32().ShouldBe(3);

        var month = await client.GetKarneAsync("month");
        month.GetProperty("won").GetProperty("count").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC3_QuoteClosedOneInstantBeforePeriodStart_IsOutside()
    {
        // Q4 starts at 2026-09-30T21:00:00Z (1 Oct 00:00 local); the second before is the 3rd quarter.
        var (_, client) = await StartAsync(
            "ac3b",
            "2026-12-07T09:00:00Z",
            Won("2026-09-30T20:59:59Z", 111m),
            new QuoteSeed(QuoteStatus.Lost, 222m, _sent, Utc("2026-09-30T20:59:59Z")),
            Won("2026-09-30T21:00:00Z", 1000m),
            new QuoteSeed(QuoteStatus.Lost, 2000m, _sent, Utc("2026-09-30T21:00:00Z")));

        var quarter = await client.GetKarneAsync("quarter");

        quarter.GetProperty("won").GetProperty("amount").GetDecimal().ShouldBe(1000m);
        quarter.GetProperty("won").GetProperty("count").GetInt32().ShouldBe(1);
        quarter.GetProperty("lost").GetProperty("amount").GetDecimal().ShouldBe(2000m);
    }

    [Fact]
    public async Task AC5_Q3_Q4_Boundary_AtIstanbulMidnight()
    {
        var quotes = new[]
        {
            Won("2026-09-30T20:59:59Z", 10m), // 30 Sep 23:59:59 local: 3rd quarter
            Won("2026-09-30T21:00:00Z", 20m), // 1 Oct 00:00:00 local: 4th quarter
            Won("2026-11-30T20:59:59Z", 30m), // 30 Nov 23:59:59 local: November
            Won("2026-11-30T21:00:00Z", 40m), // 1 Dec 00:00:00 local: December
            Won("2026-12-31T20:59:59Z", 50m), // 31 Dec 23:59:59 local: still 2026
            Won("2026-12-31T21:00:00Z", 60m), // 1 Jan 2027 00:00:00 local: next year
        };
        var (organization, _) = await StartAsync("ac5", "2026-12-07T09:00:00Z", quotes);

        async Task<decimal> WonAsync(string nowUtc, string period)
        {
            factory.Clock.SetUtcNow(Utc(nowUtc));
            var client = await factory.SignedInAsync(organization.OwnerEmail);
            return (await client.GetKarneAsync(period)).GetProperty("won").GetProperty("amount").GetDecimal();
        }

        // Fixed clock inside the 4th quarter / December / 2026.
        (await WonAsync("2026-12-07T09:00:00Z", "quarter")).ShouldBe(20m + 30m + 40m + 50m);
        (await WonAsync("2026-12-07T09:00:00Z", "month")).ShouldBe(40m + 50m);
        (await WonAsync("2026-12-07T09:00:00Z", "year")).ShouldBe(10m + 20m + 30m + 40m + 50m);

        // Fixed clock inside the 3rd quarter and in November.
        (await WonAsync("2026-09-15T09:00:00Z", "quarter")).ShouldBe(10m);
        (await WonAsync("2026-11-15T09:00:00Z", "month")).ShouldBe(30m);

        // The clock itself crossing local midnight moves the period: 30 Sep 23:59:59 local is still the 3rd quarter.
        (await WonAsync("2026-09-30T20:59:59Z", "quarter")).ShouldBe(10m);
        (await WonAsync("2026-09-30T21:00:00Z", "quarter")).ShouldBe(20m + 30m + 40m + 50m);

        // Next year's first instant (local) is outside 2026 and inside 2027.
        (await WonAsync("2027-01-15T09:00:00Z", "year")).ShouldBe(60m);
    }

    [Fact]
    public async Task AC6_Months_AreWonAmountsByIstanbulMonth_FutureMonthsAreNull()
    {
        var (organization, client) = await StartAsync(
            "ac6",
            "2026-10-15T09:00:00Z",
            Won("2026-01-31T20:59:59Z", 100m), // 31 Jan 23:59:59 local
            Won("2026-01-31T21:00:00Z", 200m), // 1 Feb 00:00:00 local
            Won("2026-10-05T09:00:00Z", 300m),
            Won("2026-10-07T09:00:00Z", 50.25m),
            new QuoteSeed(QuoteStatus.Lost, 9000m, _sent, Utc("2026-03-05T09:00:00Z")),
            new QuoteSeed(QuoteStatus.Abandoned, 8000m, _sent, Utc("2026-03-05T09:00:00Z")));

        var months = (await client.GetKarneAsync("year")).GetProperty("year").GetProperty("months").EnumerateArray().ToList();

        months.Select(m => m.GetProperty("month").GetInt32()).ShouldBe(Enumerable.Range(1, 12));
        decimal?[] expected = [100m, 200m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 350.25m, null, null];
        for (var i = 0; i < 12; i++)
        {
            var wonAmount = months[i].GetProperty("wonAmount");
            if (expected[i] is { } value)
            {
                wonAmount.GetDecimal().ShouldBe(value, $"month {i + 1}");
            }
            else
            {
                wonAmount.ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null, $"month {i + 1} has not come yet");
            }
        }

        // Later in the year the current month shows its amount and the months before it show 0.
        await factory.AddQuotesAsync(organization, [Won("2026-12-03T09:00:00Z", 400m)]);
        factory.Clock.SetUtcNow(Utc("2026-12-07T09:00:00Z"));
        var december = await (await factory.SignedInAsync(organization.OwnerEmail)).GetKarneAsync("year");
        var later = december.GetProperty("year").GetProperty("months").EnumerateArray().Select(m => m.GetProperty("wonAmount").GetDecimal()).ToList();
        later[10].ShouldBe(0m);
        later[11].ShouldBe(400m);
        december.GetProperty("year").GetProperty("wonCount").GetInt32().ShouldBe(5);
    }

    [Fact]
    public async Task AC6_QuarterMonthsAddUpToWonCard()
    {
        var (_, client) = await StartAsync(
            "ac6q",
            "2026-12-07T09:00:00Z",
            Won("2026-10-12T09:00:00Z", 1234.56m),
            Won("2026-11-03T09:00:00Z", 7000.07m),
            Won("2026-12-02T09:00:00Z", 15.37m),
            Won("2026-09-12T09:00:00Z", 999m));

        var karne = await client.GetKarneAsync("quarter");

        var months = karne.GetProperty("year").GetProperty("months").EnumerateArray().Select(m => m.GetProperty("wonAmount").GetDecimal()).ToList();
        (months[9] + months[10] + months[11]).ShouldBe(karne.GetProperty("won").GetProperty("amount").GetDecimal());
        karne.GetProperty("won").GetProperty("count").GetInt32().ShouldBe(3);
        karne.GetProperty("year").GetProperty("wonCount").GetInt32().ShouldBe(4);
    }
}
