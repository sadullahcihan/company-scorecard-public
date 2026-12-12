using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-8 (spec 0015): the Karne's overdue figure equals the Geciken figure of İşler ve Gelir (Durum: Tümü, Tahsilat: Geciken) for the same user and day.</summary>
[Trait("Category", "Integration")]
public class KarneAgreementTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC8_EqualsJobsListOverdue_ForOwnerAndSales_OnWorkedExample()
    {
        var example = await factory.SeedWorkedExampleAsync("agree");

        foreach (var email in new[] { example.Organization.OwnerEmail, example.Organization.SalesEmail, example.Organization.FinanceEmail, example.Organization.ViewerEmail })
        {
            var client = await factory.SignedInAsync(email);
            var overdue = (await client.GetKarneAsync("quarter")).OverdueOf();
            var list = await client.GetJobListAsync("status=all&collection=overdue");

            overdue.Money("amount").ShouldBe(list.GetProperty("totals").GetProperty("overdueAmount").GetDecimal(), email);
            overdue.GetProperty("jobCount").GetInt32().ShouldBe(list.GetProperty("count").GetInt32(), email);

            var overdueInvoices = 0;
            foreach (var id in list.IdsOf())
            {
                var detail = await client.GetJobAsync(id);
                overdueInvoices += detail.GetProperty("planItems").EnumerateArray().SelectMany(item => item.GetProperty("invoices").EnumerateArray()).Count(i => i.GetProperty("isOverdue").GetBoolean());
            }

            overdue.GetProperty("invoiceCount").GetInt32().ShouldBe(overdueInvoices, email);
        }
    }
}
