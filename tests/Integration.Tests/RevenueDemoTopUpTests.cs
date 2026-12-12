using System.Globalization;
using System.Text.Json;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Seeding;
using CompanyScorecard.Persistence.Seeding.DemoTopUps;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// AC-17: the revenue demo top-up (spec 0009 requirement 19). Every test works on organizations of its own and restricts the runner
/// to them (the test class shares one database), so no test depends on another or on their order.
/// </summary>
[Trait("Category", "Integration")]
public class RevenueDemoTopUpTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = DateTimeOffset.Parse("2026-12-07T09:00:00Z", CultureInfo.InvariantCulture);

    private Task RunTopUpAsync(params Guid[] organizationIds) =>
        factory.QueryDatabaseAsync(async context =>
        {
            await DemoTopUpRunner.RunAllAsync(context, factory.Clock, Ct, organizationIds);
            return 0;
        });

    [Fact]
    public async Task AC17_TopUp_GivesTheSixScenarios()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("revenue-six");

        await RunTopUpAsync(organization.Id);

        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var details = new List<JsonElement>();
        for (var number = 1; number <= 6; number++)
        {
            var response = await owner.GetAsync($"/api/jobs/by-number/IS-{number:000}", Ct);
            response.EnsureSuccessStatusCode();
            details.Add(await response.ReadJsonAsync());
        }

        var states = details.Select(d => d.GetProperty("planItems").EnumerateArray().Select(i => i.GetProperty("state").GetString()!).ToList()).ToList();

        // 1 — no plan.
        details[0].GetProperty("hasPlan").GetBoolean().ShouldBeFalse();
        // 2 — planned only.
        states[1].ShouldNotBeEmpty();
        states[1].ShouldAllBe(s => s == "PLANNED");
        details[1].GetProperty("invoicedAmount").GetDecimal().ShouldBe(0m);
        // 3 — invoiced, nothing collected, not overdue.
        states[2].ShouldContain("INVOICED");
        details[2].GetProperty("collectedAmount").GetDecimal().ShouldBe(0m);
        details[2].GetProperty("hasOverdue").GetBoolean().ShouldBeFalse();
        // 4 — partly collected and overdue.
        states[3].ShouldContain("PARTIALLY_COLLECTED");
        details[3].GetProperty("hasOverdue").GetBoolean().ShouldBeTrue();
        // 5 — fully collected: COMPLETED.
        details[4].GetProperty("status").GetString().ShouldBe("COMPLETED");
        states[4].ShouldAllBe(s => s == "COLLECTED");
        details[4].GetProperty("remainingAmount").GetDecimal().ShouldBe(0m);
        // 6 — two invoices: one overdue and uncollected, one partly collected and not overdue.
        var invoices = details[5].GetProperty("planItems").EnumerateArray().SelectMany(i => i.GetProperty("invoices").EnumerateArray()).ToList();
        invoices.Count.ShouldBe(2);
        invoices.Count(i => i.GetProperty("isOverdue").GetBoolean() && i.GetProperty("collectedAmount").GetDecimal() == 0m).ShouldBe(1);
        invoices.Count(i => !i.GetProperty("isOverdue").GetBoolean() && i.GetProperty("collectedAmount").GetDecimal() > 0m).ShouldBe(1);

        // Every plan equals its contract to the kuruş; the sums are the server's exact decimals.
        foreach (var detail in details.Where(d => d.GetProperty("hasPlan").GetBoolean()))
        {
            detail.GetProperty("planDifference").GetDecimal().ShouldBe(0m);
        }

        // The list: at least two jobs are overdue, one COMPLETED job is closed, dates are relative to today.
        (await owner.GetJobListAsync("status=all&collection=overdue")).GetProperty("count").GetInt32().ShouldBeGreaterThanOrEqualTo(2);
        (await owner.GetJobListAsync("status=closed")).GetProperty("count").GetInt32().ShouldBe(1);
        (await owner.GetJobListAsync("status=all")).GetProperty("count").GetInt32().ShouldBe(12); // the quotes of the Karne top-up each got a job; plus the targets top-up's past-collections job (plan 0016 A-5)
    }

    [Fact]
    public async Task AC17_FewerThanSixWonQuotes_AreToppedUpToSix_AndJobsComeFromTheSameConversion()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("revenue-few");
        var existing = await factory.AddJobAsync(organization, 50000m, "Zaten var");
        var demo = await factory.QueryDatabaseAsync(async context =>
        {
            var users = await context.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == organization.Id).ToListAsync(Ct);
            var customers = await context.Customers.IgnoreQueryFilters().Where(c => c.OrganizationId == organization.Id).ToListAsync(Ct);
            var org = await context.Organizations.IgnoreQueryFilters().SingleAsync(o => o.Id == organization.Id, Ct);
            var topUp = new RevenueV1DemoTopUp();
            await topUp.ApplyAsync(context, new DemoOrganization(org, users.Single(u => u.Role == Role.Owner), users.Single(u => u.Role == Role.Sales), customers), _now, Ct);
            await context.SaveChangesAsync(Ct);
            return (
                Quotes: await context.Quotes.IgnoreQueryFilters().Where(q => q.OrganizationId == organization.Id && q.Status == QuoteStatus.Won).ToListAsync(Ct),
                Jobs: await context.Jobs.IgnoreQueryFilters().Where(j => j.OrganizationId == organization.Id).OrderBy(j => j.Number).ToListAsync(Ct));
        });

        demo.Quotes.Count.ShouldBe(6);
        demo.Jobs.Count.ShouldBe(6);
        demo.Jobs.Select(j => j.Number).ShouldBe(["IS-001", "IS-002", "IS-003", "IS-004", "IS-005", "IS-006"]);
        demo.Jobs[0].Id.ShouldBe(existing.Id); // the job that was there keeps its number
        foreach (var job in demo.Jobs)
        {
            var quote = demo.Quotes.Single(q => q.Id == job.QuoteId);
            job.ContractAmount.ShouldBe(quote.ContractAmount!.Value); // through Job.FromWonQuote: the quote's contract amount
            job.CustomerId.ShouldBe(quote.CustomerId);
            job.ResponsibleUserId.ShouldBe(quote.ResponsibleUserId);
            job.Title.ShouldBe(quote.Title);
            job.PaymentTermDays.ShouldBe(30);
        }
    }

    [Fact]
    public async Task AC17_OnExistingDatabase_AddsOnlyMissing_LeavesFactsUntouched()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("revenue-existing");
        var worked = await factory.AddJobAsync(organization, 120000m, "Elle işlenmiş");
        var (itemId, invoiceId) = await factory.AddInvoicedItemAsync(organization, worked, "Tek kalem", 120000m, JobTestData.Date(2026, 11, 1), "ELLE-1", JobTestData.Date(2026, 11, 1), 45, 20000m);
        var planOnly = await factory.AddJobAsync(organization, 80000m, "Sadece planı var");
        await factory.AddPlanItemAsync(organization, planOnly, "Bir", 80000m, JobTestData.Date(2027, 1, 15));
        var untouchedBefore = await SnapshotAsync(organization.Id, worked.Id, planOnly.Id);

        await RunTopUpAsync(organization.Id);

        // The two jobs with a plan or a fact are exactly as they were ...
        (await SnapshotAsync(organization.Id, worked.Id, planOnly.Id)).ShouldBe(untouchedBefore);
        // ... the missing jobs were added after them (numbers continue), and the scenarios went to jobs without plan or fact.
        var jobs = await factory.QueryDatabaseAsync(context => context.Jobs.IgnoreQueryFilters().AsNoTracking().Where(j => j.OrganizationId == organization.Id).OrderBy(j => j.Number).ToListAsync(Ct));
        jobs.Count.ShouldBe(2 + 12); // plan 0016 A-5: the targets top-up's past-collections job is the last
        jobs.Select(j => j.Number).Distinct(StringComparer.Ordinal).Count().ShouldBe(jobs.Count);
        var counter = await factory.QueryDatabaseAsync(context => context.JobNumberCounters.IgnoreQueryFilters().SingleAsync(c => c.OrganizationId == organization.Id, Ct));
        counter.LastNumber.ShouldBe(14);
        var planned = await factory.QueryDatabaseAsync(context =>
            context.PlanItems.IgnoreQueryFilters().Where(p => p.OrganizationId == organization.Id).Select(p => p.JobId).Distinct().CountAsync(Ct));
        planned.ShouldBe(2 + 5 + 1); // scenarios 2–6 plan five jobs; scenario 1 is "no plan"; plus the A-5 past-collections job
        itemId.ShouldNotBe(Guid.Empty);
        invoiceId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task AC17_SecondRun_AddsNothing()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("revenue-twice");
        await RunTopUpAsync(organization.Id);
        var first = await CountsAsync(organization.Id);

        factory.Clock.SetUtcNow(_now.AddDays(13)); // a later day changes nothing: the marker decides
        await RunTopUpAsync(organization.Id);

        (await CountsAsync(organization.Id)).ShouldBe(first);
        first.Markers.ShouldBe(1);
        first.Jobs.ShouldBe(12); // 11 + the targets top-up's past-collections job (plan 0016 A-5)
        first.Invoices.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task AC17_NoAccountOrSecretAdded()
    {
        factory.Clock.SetUtcNow(_now);
        var organization = await factory.CreateOrganizationAsync("revenue-accounts");
        var before = await factory.QueryDatabaseAsync(async context =>
            (await context.Users.IgnoreQueryFilters().CountAsync(Ct), await context.Organizations.IgnoreQueryFilters().CountAsync(Ct), await context.Customers.IgnoreQueryFilters().CountAsync(Ct)));

        await RunTopUpAsync(organization.Id);

        var after = await factory.QueryDatabaseAsync(async context =>
            (await context.Users.IgnoreQueryFilters().CountAsync(Ct), await context.Organizations.IgnoreQueryFilters().CountAsync(Ct), await context.Customers.IgnoreQueryFilters().CountAsync(Ct)));
        after.ShouldBe(before);
        // Everything written is attributed to an existing user of the organization.
        var users = await factory.QueryDatabaseAsync(context => context.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == organization.Id).Select(u => u.Id).ToListAsync(Ct));
        var authors = await factory.QueryDatabaseAsync(async context =>
            (await context.Invoices.IgnoreQueryFilters().Where(i => i.OrganizationId == organization.Id).Select(i => i.CreatedByUserId).ToListAsync(Ct))
            .Concat(await context.Collections.IgnoreQueryFilters().Where(c => c.OrganizationId == organization.Id).Select(c => c.CreatedByUserId).ToListAsync(Ct))
            .Concat((await context.EventLogs.IgnoreQueryFilters().Where(e => e.OrganizationId == organization.Id && e.EntityType == "Job").Select(e => e.ActorUserId).ToListAsync(Ct)).Select(a => a!.Value))
            .Distinct()
            .ToList());
        authors.ShouldNotBeEmpty();
        authors.ShouldAllBe(a => users.Contains(a));
    }

    [Fact]
    public async Task AC17_OutsideDevelopment_NoTopUpRuns()
    {
        // The host in Production neither migrates nor seeds. An organization the top-up would apply to exists first.
        factory.Clock.SetUtcNow(_now);
        var eligible = await factory.CreateOrganizationAsync("revenue-prod");
        var before = await CountsAsync(eligible.Id);
        await using var production = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        var response = await production.CreateClient().GetAsync("/api/jobs", Ct);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);

        (await CountsAsync(eligible.Id)).ShouldBe(before);
        before.Markers.ShouldBe(0);
        before.Jobs.ShouldBe(0);
    }

    private async Task<(int Markers, int Jobs, int PlanItems, int Invoices, int Collections, int Events)> CountsAsync(Guid organizationId) =>
        await factory.QueryDatabaseAsync(async context =>
            (await context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationId && e.EntityType == DemoTopUpRunner.MarkerEntityType && e.Event == RevenueV1DemoTopUp.MarkerKey, Ct),
             await context.Jobs.IgnoreQueryFilters().CountAsync(j => j.OrganizationId == organizationId, Ct),
             await context.PlanItems.IgnoreQueryFilters().CountAsync(p => p.OrganizationId == organizationId, Ct),
             await context.Invoices.IgnoreQueryFilters().CountAsync(i => i.OrganizationId == organizationId, Ct),
             await context.Collections.IgnoreQueryFilters().CountAsync(c => c.OrganizationId == organizationId, Ct),
             await context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organizationId && e.EntityType == "Job", Ct)));

    /// <summary>Every column of the given jobs and of their plan items, invoices and collections, as text (equal text = nothing changed).</summary>
    private Task<string> SnapshotAsync(Guid organizationId, params Guid[] jobIds) =>
        factory.QueryDatabaseAsync(async context =>
        {
            static string Dump(object row) => JsonSerializer.Serialize(row, row.GetType());
            var jobs = (await context.Jobs.IgnoreQueryFilters().AsNoTracking().Where(j => j.OrganizationId == organizationId && jobIds.Contains(j.Id)).OrderBy(j => j.Id).ToListAsync(Ct)).Select(Dump);
            var items = (await context.PlanItems.IgnoreQueryFilters().AsNoTracking().Where(p => jobIds.Contains(p.JobId)).OrderBy(p => p.Id).ToListAsync(Ct)).Select(Dump);
            var invoices = (await context.Invoices.IgnoreQueryFilters().AsNoTracking().Where(i => jobIds.Contains(i.JobId)).OrderBy(i => i.Id).ToListAsync(Ct)).Select(Dump);
            var collections = (await context.Collections.IgnoreQueryFilters().AsNoTracking().Where(c => jobIds.Contains(c.JobId)).OrderBy(c => c.Id).ToListAsync(Ct)).Select(Dump);
            return string.Join("\n", jobs.Concat(items).Concat(invoices).Concat(collections));
        });
}

/// <summary>AC-17: the Development start-up gives the demo organizations their jobs (the one initializer line is the Karne one).</summary>
[Trait("Category", "Integration")]
public class RevenueDemoTopUpInitializerTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC17_DevelopmentInitializer_GivesEveryDemoOrganizationItsJobs_AndASecondStartAddsNothing()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-12-07T09:00:00Z", CultureInfo.InvariantCulture));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DevelopmentSeedPasswords.OwnerKey] = factory.OwnerPassword,
                [DevelopmentSeedPasswords.ViewerKey] = factory.ViewerPassword,
            })
            .Build();

        await factory.Services.InitializeDevelopmentDatabaseAsync(configuration, Ct);
        var first = await CountsAsync();
        await factory.Services.InitializeDevelopmentDatabaseAsync(configuration, Ct);

        var owner = await factory.SignedInAsAsync(SeededUsers.BoreasOwner);
        var list = await owner.GetJobListAsync("status=all");
        list.GetProperty("count").GetInt32().ShouldBeGreaterThanOrEqualTo(6);
        (await owner.GetJobListAsync("collection=overdue")).GetProperty("count").GetInt32().ShouldBeGreaterThanOrEqualTo(2);
        (await owner.GetJobListAsync("status=closed")).GetProperty("count").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        (await CountsAsync()).ShouldBe(first);
    }

    private Task<(int Jobs, int PlanItems, int Invoices, int Collections, int Events)> CountsAsync() =>
        factory.QueryDatabaseAsync(async (ScorecardDbContext context) =>
            (await context.Jobs.IgnoreQueryFilters().CountAsync(Ct),
             await context.PlanItems.IgnoreQueryFilters().CountAsync(Ct),
             await context.Invoices.IgnoreQueryFilters().CountAsync(Ct),
             await context.Collections.IgnoreQueryFilters().CountAsync(Ct),
             await context.EventLogs.IgnoreQueryFilters().CountAsync(Ct)));
}
