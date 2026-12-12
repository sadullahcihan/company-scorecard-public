using System.Net;
using System.Text.Json;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-8: the Karne of organization A counts only A's quotes in every card, bucket and month.</summary>
[Trait("Category", "Integration")]
public class KarneTenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateOnly _today = new(2026, 12, 7);

    private static DateTimeOffset Local(int daysAgo) =>
        new(_today.AddDays(-daysAgo).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Unspecified), TimeSpan.FromHours(3));

    /// <summary>Quotes in every bucket, card and month, scaled so no figure of A equals one of B.</summary>
    private static QuoteSeed[] Quotes(decimal scale) =>
    [
        new(QuoteStatus.Draft, 11m * scale),
        new(QuoteStatus.Sent, 100m * scale, Local(5), ValidUntil: _today.AddDays(5)),
        new(QuoteStatus.RevisedSent, 200m * scale, Local(45), ValidUntil: _today.AddDays(-2)),
        new(QuoteStatus.Sent, 400m * scale, Local(90), ValidUntil: _today.AddDays(-9)),
        new(QuoteStatus.Won, 700m * scale, Local(60), Local(3), 700m * scale),
        new(QuoteStatus.Won, 800m * scale, Local(150), Local(120), 800m * scale),
        new(QuoteStatus.Lost, 300m * scale, Local(60), Local(4)),
        new(QuoteStatus.Abandoned, 50m * scale, Local(60), Local(5)),
    ];

    private async Task<(TestOrganization A, TestOrganization B)> TwoOrganizationsAsync()
    {
        factory.Clock.SetUtcNow(KarneTestData.KarneNow);
        var a = await factory.CreateOrganizationAsync("isoA");
        var b = await factory.CreateOrganizationAsync("isoB");
        await factory.AddQuotesAsync(a, Quotes(1m));
        await factory.AddQuotesAsync(b, Quotes(1000m));
        await factory.AddQuotesAsync(b, [new QuoteSeed(QuoteStatus.Sent, 123m, Local(1)), new QuoteSeed(QuoteStatus.Won, 9m, Local(10), Local(2), 9m)]);
        return (a, b);
    }

    private static void ShouldBeFiguresOfA(JsonElement karne)
    {
        karne.GetProperty("quoteCount").GetInt32().ShouldBe(8);
        var open = karne.GetProperty("open");
        open.GetProperty("count").GetInt32().ShouldBe(3);
        open.GetProperty("amount").GetDecimal().ShouldBe(700m);
        open.GetProperty("expiredCount").GetInt32().ShouldBe(2);
        var aging = open.GetProperty("aging").EnumerateArray().ToList();
        aging.Select(b => (b.GetProperty("count").GetInt32(), b.GetProperty("amount").GetDecimal())).ShouldBe([(1, 100m), (1, 200m), (1, 400m)]);
        karne.GetProperty("won").GetProperty("count").GetInt32().ShouldBe(2);
        karne.GetProperty("won").GetProperty("amount").GetDecimal().ShouldBe(1500m);
        karne.GetProperty("lost").GetProperty("amount").GetDecimal().ShouldBe(300m);
        karne.GetProperty("abandoned").GetProperty("amount").GetDecimal().ShouldBe(50m);
        karne.GetProperty("winRatePercent").GetInt32().ShouldBe(67);
        var year = karne.GetProperty("year");
        year.GetProperty("wonCount").GetInt32().ShouldBe(2);
        var months = year.GetProperty("months").EnumerateArray().Select(m => m.GetProperty("wonAmount").GetDecimal()).ToList();
        months[11].ShouldBe(700m);
        months[7].ShouldBe(800m);
        months.Sum().ShouldBe(1500m); // nothing of B in any month
    }

    [Fact]
    public async Task AC8_KarneOfA_CountsOnlyAsQuotes_InEveryCardBucketAndMonth()
    {
        var (a, _) = await TwoOrganizationsAsync();
        var client = await factory.SignedInAsync(a.OwnerEmail);

        ShouldBeFiguresOfA(await client.GetKarneAsync("year"));
    }

    [Fact]
    public async Task AC8_OrganizationIdInQueryOrHeader_IsIgnored()
    {
        var (a, b) = await TwoOrganizationsAsync();
        var client = await factory.SignedInAsync(a.OwnerEmail);
        client.DefaultRequestHeaders.Add("X-Organization-Id", b.Id.ToString());
        client.DefaultRequestHeaders.Add("OrganizationId", b.Id.ToString());

        var response = await client.GetAsync($"/api/scorecard/karne?period=year&organizationId={b.Id}&organization={b.Name}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        ShouldBeFiguresOfA(await response.ReadJsonAsync());
    }

    [Fact]
    public async Task AC8_UserOfB_SeesOnlyB()
    {
        var (a, b) = await TwoOrganizationsAsync();
        var viewerOfB = await factory.SignedInAsync(b.ViewerEmail);

        var karne = await viewerOfB.GetKarneAsync("year");

        karne.GetProperty("quoteCount").GetInt32().ShouldBe(10);
        karne.GetProperty("open").GetProperty("count").GetInt32().ShouldBe(4);
        karne.GetProperty("open").GetProperty("amount").GetDecimal().ShouldBe(700_123m);
        karne.GetProperty("won").GetProperty("amount").GetDecimal().ShouldBe(1_500_009m);
        karne.GetProperty("lost").GetProperty("amount").GetDecimal().ShouldBe(300_000m);

        // A's own call is unchanged by B's data.
        ShouldBeFiguresOfA(await (await factory.SignedInAsync(a.OwnerEmail)).GetKarneAsync("year"));
    }
}
