using System.Diagnostics;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Constraint: the Karne answers within the scorecard budget (under 2 s) at 2,000 quotes per organization.</summary>
[Trait("Category", "Integration")]
public class KarneBudgetTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static IEnumerable<QuoteSeed> ManyQuotes(DateTimeOffset now, int count)
    {
        var statuses = new[] { QuoteStatus.Draft, QuoteStatus.Sent, QuoteStatus.RevisedSent, QuoteStatus.Won, QuoteStatus.Lost, QuoteStatus.Abandoned };
        for (var i = 0; i < count; i++)
        {
            var status = statuses[i % statuses.Length];
            var sent = now.AddDays(-(i % 300));
            var closed = sent.AddDays(5) < now ? sent.AddDays(5) : now;
            yield return status switch
            {
                QuoteStatus.Draft => new QuoteSeed(status, 1000m + i),
                QuoteStatus.Sent or QuoteStatus.RevisedSent => new QuoteSeed(status, 1000m + i, sent),
                QuoteStatus.Won => new QuoteSeed(status, 1000m + i, sent, closed, 1000m + i),
                _ => new QuoteSeed(status, 1000m + i, sent, closed),
            };
        }
    }

    [Fact]
    public async Task Budget_TwoThousandQuotesPerOrganization_AnswersUnderTwoSeconds()
    {
        factory.Clock.SetUtcNow(KarneTestData.KarneNow);
        var first = await factory.CreateOrganizationAsync("budgetA");
        var second = await factory.CreateOrganizationAsync("budgetB");
        await factory.AddQuotesAsync(first, ManyQuotes(KarneTestData.KarneNow, 2000));
        await factory.AddQuotesAsync(second, ManyQuotes(KarneTestData.KarneNow, 2000));
        var client = await factory.SignedInAsync(first.OwnerEmail);

        var stopwatch = Stopwatch.StartNew();
        var karne = await client.GetKarneAsync("year");
        stopwatch.Stop();

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
        karne.GetProperty("quoteCount").GetInt32().ShouldBe(2000);
    }
}
