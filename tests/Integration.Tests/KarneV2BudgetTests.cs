using System.Diagnostics;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Requirement 13 / AC-12 (spec 0015): the Karne with both cards answers under 2 s at the stated volumes.</summary>
[Trait("Category", "Integration")]
public class KarneV2BudgetTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const int Jobs = 1000;
    private const int Invoices = 6000;
    private const int Collections = 10000;
    private const int Expenses = 12000;

    /// <summary>The Requirement 13 volumes on one organization; reused by the spec 0016 budget test (TargetsBudgetTests).</summary>
    internal static Task SeedVolumesAsync(ScorecardApiFactory factory, TestOrganization organization, string tag) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var now = factory.Clock.GetUtcNow();
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            var quotes = new List<Quote>(Jobs);
            var jobs = new List<Job>(Jobs);
            for (var i = 0; i < Jobs; i++)
            {
                var at = now.AddDays(-(i % 900));
                var quote = new Quote
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organization.Id,
                    Number = $"B{tag}-{i:00000}",
                    Year = at.Year,
                    CustomerId = organization.CustomerId,
                    ResponsibleUserId = organization.OwnerId,
                    Title = "Bütçe işi",
                    Status = QuoteStatus.Won,
                    Amount = 100000m,
                    ContractAmount = 100000m,
                    ValidUntil = DateOnly.FromDateTime(at.UtcDateTime).AddDays(30),
                    SentAt = at,
                    ClosedAt = at,
                    ClosedByUserId = organization.OwnerId,
                    CreatedAt = at,
                    LastChangedAt = at,
                };
                quotes.Add(quote);
                jobs.Add(Job.FromWonQuote(quote, Job.FormatNumber(i + 1), at));
            }

            context.Quotes.AddRange(quotes);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            context.Jobs.AddRange(jobs);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);

            var items = new List<PlanItem>(Invoices);
            var invoices = new List<Invoice>(Invoices);
            for (var i = 0; i < Invoices; i++)
            {
                var job = jobs[i % Jobs];
                var date = today.AddDays(-(i % 1000));
                var item = new PlanItem
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organization.Id,
                    JobId = job.Id,
                    Position = i / Jobs,
                    Name = "Kalem",
                    Type = PlanItemType.Installment,
                    ExpectedDate = date,
                    Amount = 10000m + i,
                };
                items.Add(item);
                invoices.Add(new Invoice
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organization.Id,
                    JobId = job.Id,
                    PlanItemId = item.Id,
                    Number = $"FT-{tag}-{i:00000}",
                    InvoiceDate = date,
                    Amount = item.Amount,
                    PaymentTermDays = 30,
                    DueDate = date.AddDays(30),
                    CreatedByUserId = organization.OwnerId,
                    CancelledAt = i % 50 == 0 ? now : null,
                    CancelledByUserId = i % 50 == 0 ? organization.OwnerId : null,
                });
            }

            context.PlanItems.AddRange(items);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            context.Invoices.AddRange(invoices);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);

            var collections = new List<Collection>(Collections);
            for (var i = 0; i < Collections; i++)
            {
                var invoice = invoices[i % Invoices];
                collections.Add(new Collection
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organization.Id,
                    JobId = invoice.JobId,
                    InvoiceId = invoice.Id,
                    CollectionDate = today.AddDays(-(i % 900)),
                    Amount = 2500m,
                    CreatedByUserId = organization.OwnerId,
                    CancelledAt = i % 40 == 0 ? now : null,
                    CancelledByUserId = i % 40 == 0 ? organization.OwnerId : null,
                });
            }

            context.Collections.AddRange(collections);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);

            var category = context.ExpenseCategories.IgnoreQueryFilters().Where(c => c.OrganizationId == organization.Id).Select(c => c.Id).First();
            var expenses = new List<Expense>(Expenses);
            for (var i = 0; i < Expenses; i++)
            {
                var date = today.AddDays(-(i % 1000));
                var paid = i % 3 != 0;
                expenses.Add(new Expense
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organization.Id,
                    ExpenseDate = date,
                    Amount = 500m + i % 97,
                    CategoryId = category,
                    JobId = i % 2 == 0 ? jobs[i % Jobs].Id : null,
                    PaymentStatus = paid ? PaymentStatus.Paid : PaymentStatus.ToPay,
                    PaidOn = paid ? date : null,
                    DueOn = paid ? null : date.AddDays(10),
                    CreatedByUserId = organization.OwnerId,
                    CreatedAt = now,
                });
            }

            context.Expenses.AddRange(expenses);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return 0;
        });

    [Fact]
    public async Task Budget_RequirementThirteenVolumes_AnswersUnderTwoSeconds()
    {
        factory.Clock.SetUtcNow(KarneV2TestData.Today);
        var first = await factory.CreateOrganizationAsync("v2budgetA");
        var second = await factory.CreateOrganizationAsync("v2budgetB");
        await SeedVolumesAsync(factory, first, "A");
        await SeedVolumesAsync(factory, second, "B");
        var quotes = Enumerable.Range(0, 6000).Select(i => new QuoteSeed(QuoteStatus.Draft, 1000m + i));
        await factory.AddQuotesAsync(first, quotes);
        // A bulk-loaded table has no statistics until autovacuum analyzes it; production reads run on analyzed tables.
        await factory.QueryDatabaseAsync(async context =>
        {
            await context.Database.ExecuteSqlRawAsync("ANALYZE", ApiClientExtensions.Ct);
            return 0;
        });
        var owner = await factory.SignedInAsync(first.OwnerEmail);
        var sales = await factory.SignedInAsync(first.SalesEmail);
        await owner.GetKarneAsync("year"); // warm-up: connection and query plans

        foreach (var client in new[] { owner, sales })
        {
            var stopwatch = Stopwatch.StartNew();
            var karne = await client.GetKarneAsync("year");
            stopwatch.Stop();

            stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
            karne.GetProperty("quoteCount").GetInt32().ShouldBe(6000 + Jobs);
        }

        (await owner.GetKarneAsync("year")).OverdueOf().GetProperty("invoiceCount").GetInt32().ShouldBeGreaterThan(0);
    }
}
