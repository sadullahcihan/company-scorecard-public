using System.Diagnostics;
using CompanyScorecard.Application.Features.Targets;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>
/// Requirement 15 / AC-14 (spec 0016): Hedefler and the Karne each answer under 2 s for an organization with the spec 0015 Requirement 13 volumes
/// (the KarneV2BudgetTests loader) plus three years of targets and 500 history records.
/// </summary>
[Trait("Category", "Integration")]
public class TargetsBudgetTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const int HistoryRecords = 500;

    private Task SeedTargetsAsync(TestOrganization organization) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var now = factory.Clock.GetUtcNow();
            Guid header2026 = default;
            foreach (var year in new[] { 2025, 2026, 2027 })
            {
                var header = new TargetYear { Id = Guid.CreateVersion7(), OrganizationId = organization.Id, Year = year, Metric = TargetMetric.CollectedRevenue, CreatedAt = now };
                context.TargetYears.Add(header);
                header2026 = year == 2026 ? header.Id : header2026;
                for (var month = 1; month <= 12; month++)
                {
                    context.Targets.Add(new Target
                    {
                        Id = Guid.CreateVersion7(),
                        OrganizationId = organization.Id,
                        TargetYearId = header.Id,
                        Month = new DateOnly(year, month, 1),
                        Amount = 200000m + (month * 1000m),
                        CreatedAt = now,
                    });
                }
            }

            for (var i = 0; i < HistoryRecords; i++)
            {
                var month = (i % 12) + 1;
                var at = now.AddMinutes(-(HistoryRecords - i) * 7);
                context.EventLogs.Add(new CompanyScorecard.Domain.Entities.EventLog
                {
                    Id = Guid.CreateVersion7(at),
                    OrganizationId = organization.Id,
                    EntityType = TargetEventWriter.EntityType,
                    EntityId = header2026,
                    Event = nameof(TargetEventType.TargetChanged),
                    ActorUserId = organization.OwnerId,
                    Detail = TargetEventWriter.DetailOf(2026, month),
                    Payload = TargetEventWriter.BuildPayload(100000m + i, 200000m + (month * 1000m)),
                    CreatedAt = at,
                });
            }

            await context.SaveChangesAsync(Ct);
            return 0;
        });

    [Fact]
    public async Task Budget_Requirement15_UnderTwoSeconds()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var first = await factory.CreateOrganizationAsync("tbudgetA");
        var second = await factory.CreateOrganizationAsync("tbudgetB");
        await KarneV2BudgetTests.SeedVolumesAsync(factory, first, "A");
        await KarneV2BudgetTests.SeedVolumesAsync(factory, second, "B");
        await SeedTargetsAsync(first);
        await SeedTargetsAsync(second);
        // A bulk-loaded table has no statistics until autovacuum analyzes it; production reads run on analyzed tables.
        await factory.QueryDatabaseAsync(async context =>
        {
            await context.Database.ExecuteSqlRawAsync("ANALYZE", Ct);
            return 0;
        });
        var owner = await factory.SignedInAsync(first.OwnerEmail);
        await owner.GetTargetsAsync(2026); // warm-up: connection and query plans
        await owner.GetKarneAsync("year");

        var stopwatch = Stopwatch.StartNew();
        var hedefler = await owner.GetTargetsAsync(2026);
        stopwatch.Stop();
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
        hedefler.GetProperty("history").EnumerateArray().Sum(g => g.GetProperty("changes").GetArrayLength()).ShouldBe(HistoryRecords);
        hedefler.GetProperty("monthsWithTarget").GetInt32().ShouldBe(12);

        foreach (var period in new[] { "month", "quarter", "year" })
        {
            stopwatch.Restart();
            var karne = await owner.GetKarneAsync(period);
            stopwatch.Stop();
            stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2), period);
            karne.TargetOf().GetProperty("changedDuringPeriod").GetBoolean().ShouldBeTrue(period);
        }
    }
}
