using System.Net;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Amendment A-1: the Development demo data — a filled pipeline per organization, idempotent, consistent with the commands' output.</summary>
[Trait("Category", "Integration")]
public class DevelopmentDemoDataTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task A1_DemoData_FillsEveryStatusPerOrganization_AndIsIdempotent()
    {
        await SeedDemoAsync();
        var now = factory.Clock.GetUtcNow();

        foreach (var organizationName in new[] { SeededUsers.BoreasName, SeededUsers.KuzeyName })
        {
            var organizationId = await factory.OrganizationIdAsync(organizationName);
            var customers = await factory.CustomersOfAsync(organizationName);
            var quotes = await factory.QuotesOfAsync(organizationName);

            customers.Count.ShouldBeInRange(6, 8);
            customers.ShouldAllBe(c => !string.IsNullOrWhiteSpace(c.Contact) && c.Tags.Count > 0 && c.OrganizationId == organizationId);
            quotes.Count.ShouldBeInRange(12, 14);
            quotes.ShouldAllBe(q => q.OrganizationId == organizationId);
            quotes.Select(q => q.Status).Distinct().ShouldBe(Enum.GetValues<QuoteStatus>(), ignoreOrder: true);

            // Numbers come from the counter: unique, TKF-YYYY-NNN, consecutive per year, and the counter agrees.
            quotes.Select(q => q.Number).Distinct(StringComparer.Ordinal).Count().ShouldBe(quotes.Count);
            foreach (var year in quotes.GroupBy(q => q.Year))
            {
                year.Select(q => q.Number).Order(StringComparer.Ordinal).ShouldBe(Enumerable.Range(1, year.Count()).Select(n => $"TKF-{year.Key}-{n:000}"));
                var counter = await factory.QueryDatabaseAsync(c => c.QuoteNumberCounters.IgnoreQueryFilters().SingleAsync(x => x.OrganizationId == organizationId && x.Year == year.Key));
                counter.LastNumber.ShouldBe(year.Count());
            }

            // Revision chains R0..R2 exist; lost quotes have a reason; won ones a contract amount.
            var longest = 0;
            foreach (var quote in quotes)
            {
                var revisions = await factory.RevisionsOfAsync(quote.Id);
                if (quote.Status == QuoteStatus.Draft)
                {
                    revisions.ShouldBeEmpty();
                }
                else
                {
                    revisions.Select(r => r.Number).ShouldBe(Enumerable.Range(0, quote.CurrentRevision + 1), $"{quote.Number} {quote.Status}");
                    revisions[^1].Amount.ShouldBe(quote.Amount);
                    revisions[^1].ValidUntil.ShouldBe(quote.ValidUntil);
                    revisions.Skip(1).ShouldAllBe(r => !string.IsNullOrWhiteSpace(r.ChangeNote));
                }

                longest = Math.Max(longest, quote.CurrentRevision);
                if (quote.Status == QuoteStatus.Lost)
                {
                    quote.LostReason.ShouldNotBeNull();
                }

                if (quote.Status == QuoteStatus.Won)
                {
                    quote.ContractAmount.ShouldBe(quote.Amount);
                }

                if (quote.SentAt is { } sentAt)
                {
                    (now - sentAt).ShouldBeInRange(TimeSpan.Zero, TimeSpan.FromDays(60), $"{quote.Number} was sent within the last 60 days");
                }

                // One event per create, send, revision and closing — the way the commands write them.
                var expected = new List<string> { "Created" };
                if (quote.SentAt is not null)
                {
                    expected.Add("Sent");
                }

                expected.AddRange(Enumerable.Repeat("Revised", quote.CurrentRevision));
                if (quote.Status is QuoteStatus.Won or QuoteStatus.Lost or QuoteStatus.Abandoned)
                {
                    expected.Add(quote.Status.ToString());
                }

                (await factory.EventsOfAsync(quote.Id)).Select(e => e.Event).ShouldBe(expected, $"{quote.Number} {quote.Status}");
            }

            longest.ShouldBeGreaterThanOrEqualTo(2);
            quotes.Count(q => q.Status == QuoteStatus.RevisedSent && q.CurrentRevision >= 2).ShouldBeGreaterThanOrEqualTo(1);

            // One open quote is past its validity date; a revised chain reaches R2; ages are spread out.
            var today = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(3)).DateTime);
            quotes.Count(q => q.Status is QuoteStatus.Draft or QuoteStatus.Sent or QuoteStatus.RevisedSent && q.ValidUntil < today).ShouldBe(1);
        }

        // Idempotent: a second run adds nothing.
        var countsBefore = await CountsAsync();
        await SeedDemoAsync();
        await SeedBaseAsync();
        (await CountsAsync()).ShouldBe(countsBefore);
    }

    [Fact]
    public async Task A1_DemoData_ShowsInTheApi_AsTheUserOfThatOrganization()
    {
        await SeedDemoAsync();
        var viewer = await factory.SignedInAsAsync(SeededUsers.BoreasViewer);
        var stored = await factory.QuotesOfAsync(SeededUsers.BoreasName);

        var open = await (await viewer.GetAsync("/api/quotes", Ct)).ReadJsonAsync();
        var all = await (await viewer.GetAsync("/api/quotes?status=all", Ct)).ReadJsonAsync();

        all.GetProperty("count").GetInt32().ShouldBe(stored.Count);
        all.GetProperty("totalAmount").GetDecimal().ShouldBe(stored.Sum(q => q.Amount));
        open.GetProperty("count").GetInt32().ShouldBe(stored.Count(q => q.Status is QuoteStatus.Draft or QuoteStatus.Sent or QuoteStatus.RevisedSent));
        open.GetProperty("items").EnumerateArray().Count(i => i.GetProperty("isExpired").GetBoolean()).ShouldBe(1);
        open.GetProperty("items").EnumerateArray().Max(i => i.GetProperty("ageDays").GetInt32()).ShouldBeGreaterThan(30);

        // The chain of a revised quote reads back through the detail endpoint.
        var revised = stored.First(q => q.Status == QuoteStatus.RevisedSent && q.CurrentRevision == 2);
        var detail = await viewer.GetQuoteAsync(revised.Id);
        detail.GetProperty("revisions").EnumerateArray().Select(r => r.GetProperty("number").GetInt32()).ShouldBe([0, 1, 2]);
    }

    [Fact]
    public async Task A1_SalesAndFinanceUsers_AreSeededPerOrganization_WithTheSharedPasswords()
    {
        foreach (var email in new[] { SeededUsers.BoreasSales, SeededUsers.BoreasFinance, SeededUsers.KuzeySales, SeededUsers.KuzeyFinance })
        {
            var client = await factory.SignedInAsAsync(email);
            var me = await (await client.GetAsync("/api/me", Ct)).ReadJsonAsync();
            me.GetProperty("role").GetString().ShouldBe(email.StartsWith("burcu", StringComparison.Ordinal) || email.StartsWith("deniz", StringComparison.Ordinal) ? "Sales" : "Finance");
        }

        // Each user belongs to their own organization only.
        var boreasId = await factory.OrganizationIdAsync(SeededUsers.BoreasName);
        var all = await factory.QueryDatabaseAsync(c => c.Users.IgnoreQueryFilters().AsNoTracking().ToListAsync(Ct));
        all.Where(u => u.Email.EndsWith("@boreas.com.tr", StringComparison.Ordinal)).ShouldAllBe(u => u.OrganizationId == boreasId);
        all.Where(u => u.Email.EndsWith("@kuzeyyapi.com.tr", StringComparison.Ordinal)).ShouldAllBe(u => u.OrganizationId != boreasId);
    }

    private Task SeedBaseAsync() =>
        factory.QueryDatabaseAsync(async context =>
        {
            await new DevelopmentDataSeeder(context, factory.Hasher).SeedAsync(new DevelopmentSeedPasswords(factory.OwnerPassword, factory.ViewerPassword), Ct);
            return 0;
        });

    private Task SeedDemoAsync() =>
        factory.QueryDatabaseAsync(async context =>
        {
            await new DevelopmentDataSeeder(context, factory.Hasher).SeedDemoQuotesAsync(factory.Clock, Ct);
            return 0;
        });

    private Task<(int Customers, int Quotes, int Revisions, int Events, int Users)> CountsAsync() =>
        factory.QueryDatabaseAsync(async (ScorecardDbContext context) =>
            (await context.Customers.IgnoreQueryFilters().CountAsync(Ct),
             await context.Quotes.IgnoreQueryFilters().CountAsync(Ct),
             await context.QuoteRevisions.IgnoreQueryFilters().CountAsync(Ct),
             await context.EventLogs.IgnoreQueryFilters().CountAsync(Ct),
             await context.Users.IgnoreQueryFilters().CountAsync(Ct)));
}

/// <summary>Amendment A-1: an older Development database (organizations with Owner and Viewer only) gains the Sales and Finance users.</summary>
[Trait("Category", "Integration")]
public class DevelopmentBaseSeedTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task A1_BaseSeed_AddsMissingSalesAndFinanceUsers_ToAnExistingDatabase()
    {
        var removed = await factory.QueryDatabaseAsync(async context =>
        {
            var salesAndFinance = await context.Users.IgnoreQueryFilters().Where(u => u.Role == Role.Sales || u.Role == Role.Finance).ToListAsync(Ct);
            context.Users.RemoveRange(salesAndFinance);
            await context.SaveChangesAsync(Ct);
            return salesAndFinance.Count;
        });
        removed.ShouldBe(4);

        var customersBefore = (await factory.CustomersOfAsync(SeededUsers.BoreasName)).Count;
        await factory.QueryDatabaseAsync(async context =>
        {
            await new DevelopmentDataSeeder(context, factory.Hasher).SeedAsync(new DevelopmentSeedPasswords(factory.OwnerPassword, factory.ViewerPassword), Ct);
            return 0;
        });

        (await factory.QueryDatabaseAsync(c => c.Users.IgnoreQueryFilters().CountAsync(Ct))).ShouldBe(8);
        (await factory.CustomersOfAsync(SeededUsers.BoreasName)).Count.ShouldBe(customersBefore, "existing organizations keep their customers");
        foreach (var email in new[] { SeededUsers.BoreasSales, SeededUsers.BoreasFinance, SeededUsers.KuzeySales, SeededUsers.KuzeyFinance })
        {
            (await factory.SignedInAsAsync(email)).DefaultRequestHeaders.Authorization.ShouldNotBeNull();
        }
    }
}

/// <summary>Spec 0013: the seeder and the test helpers write current-format credentials; the seeder never rewrites an existing user.</summary>
[Trait("Category", "Integration")]
public class DevelopmentSeedCredentialTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task CB1_SeededAndHelperUsers_HaveCurrentFormatCredentials()
    {
        var organization = await factory.CreateOrganizationAsync("cb1-helpers");
        var extra = await factory.AddUserAsync(organization, Role.Sales, "extra");

        var users = await UpgradeFixture.AllUsersAsync(factory);

        users.Count.ShouldBeGreaterThanOrEqualTo(8 + 4 + 1);
        users.ShouldAllBe(u => u.Salt.Length == 0);
        foreach (var user in users)
        {
            var info = PasswordCredentialFormat.Describe(new PasswordCredential(user.Hash, user.Salt));
            info.Kind.ShouldBe(PasswordCredentialKind.IdentityV3, user.Email);
            info.Prf.ShouldBe(PasswordHashing.HmacSha512PrfId);
            info.IterationCount.ShouldBe(PasswordHashing.CurrentIterationCount);
        }

        // two users with the same password get different credentials (own salt)
        var sameSecret = users.Where(u => u.Email.StartsWith("owner-", StringComparison.Ordinal) || u.Id == extra.Id).Select(u => Convert.ToBase64String(u.Hash)).ToList();
        sameSecret.Distinct(StringComparer.Ordinal).Count().ShouldBe(sameSecret.Count);
        users.Select(u => Convert.ToBase64String(u.Hash)).Distinct(StringComparer.Ordinal).Count().ShouldBe(users.Count);
    }

    [Fact]
    public async Task PB5_SeederRerun_LeavesExistingCredentialsByteIdentical()
    {
        // One seeded user holds the legacy shape (raw bytes: a 64-byte hash, a 128-byte key in the salt column — no helper writes
        // it since spec 0017); re-running SeedAsync must not touch it or the others. Spec 0017 (requirement 14) supersedes PB-5 for
        // that user in Development only: the separate RepairSeedCredentialsAsync replaces it (SeedCredentialRepairTests).
        var legacy = new PasswordCredential(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64), System.Security.Cryptography.RandomNumberGenerator.GetBytes(128));
        var original = await factory.QueryDatabaseAsync(async context =>
        {
            var user = await context.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == SeededUsers.BoreasOwner, Ct);
            var saved = (user.PasswordHash, user.PasswordSalt);
            user.PasswordHash = legacy.Hash;
            user.PasswordSalt = legacy.Salt;
            await context.SaveChangesAsync(Ct);
            return saved;
        });
        try
        {
            await AssertRerunKeepsCredentialsAsync(legacy);
        }
        finally
        {
            // The class shares one database: put the seeded owner back, or CB1 (all users current-format) fails whenever
            // xUnit happens to run this test first. The order depends on the test assembly's path, so it differs per worktree.
            await factory.QueryDatabaseAsync(async context =>
            {
                var user = await context.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == SeededUsers.BoreasOwner, Ct);
                user.PasswordHash = original.PasswordHash;
                user.PasswordSalt = original.PasswordSalt;
                await context.SaveChangesAsync(Ct);
                return 0;
            });
        }
    }

    private async Task AssertRerunKeepsCredentialsAsync(PasswordCredential legacy)
    {
        var before = await UpgradeFixture.AllUsersAsync(factory);

        await factory.QueryDatabaseAsync(async context =>
        {
            await new DevelopmentDataSeeder(context, factory.Hasher).SeedAsync(new DevelopmentSeedPasswords(factory.OwnerPassword, factory.ViewerPassword), Ct);
            return 0;
        });

        var after = await UpgradeFixture.AllUsersAsync(factory);
        after.Count.ShouldBe(before.Count);
        for (var i = 0; i < before.Count; i++)
        {
            after[i].SameAs(before[i]).ShouldBeTrue(before[i].Email);
        }

        after.Single(u => u.Email == SeededUsers.BoreasOwner).Hash.ShouldBe(legacy.Hash, "the seeder does not rewrite an existing user");
    }
}
