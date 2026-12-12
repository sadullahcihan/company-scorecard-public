using CompanyScorecard.Application.Features.Targets;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Seeding.DemoTopUps;

/// <summary>
/// Spec 0016 demo data (requirement 16, plan R4), per organization: collected-revenue targets for every month of the previous and the current
/// calendar year (fixed round amounts), each with its <c>TargetSet</c> history record backdated to 31.12 of the year before the previous one
/// (so none is "after month start"), and one <c>TargetChanged</c> on the current month dated the seed instant (tagged on the panel, and the
/// Karne band shows "hedef dönem içinde değişti"). The actor is the demo Owner. A year that already has a header is left alone (adds only).
/// The history is written as the save command writes it (<see cref="TargetEventWriter"/>'s entity type, detail and payload). The key has no
/// data dependency and sorts last (T-18).
/// </summary>
public sealed class TargetsV1DemoTopUp : IDemoDataTopUp
{
    public const string MarkerKey = "targets-v1";

    /// <summary>Oca–Ara of the current year (the AC-1 amounts); the previous year's are 20.000 lower.</summary>
    private static readonly decimal[] _currentYear = [180000, 180000, 200000, 200000, 220000, 220000, 200000, 150000, 220000, 300000, 280000, 320000];

    /// <summary>The current month's target before the demo change (lowered by this much at the seed instant).</summary>
    private const decimal ChangedBy = 40000m;

    public string Key => MarkerKey;

    public async Task ApplyAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var organizationId = organization.Organization.Id;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.Organization.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var backdated = LocalNoon(new DateOnly(today.Year - 2, 12, 31), zone);

        foreach (var year in new[] { today.Year - 1, today.Year })
        {
            // T-2 — written reason: no signed-in user at start-up, so the tenant filter would hide every row; the read is scoped to this organization.
            var exists = await context.TargetYears.IgnoreQueryFilters()
                .AnyAsync(t => t.OrganizationId == organizationId && t.Year == year && t.Metric == TargetMetric.CollectedRevenue, cancellationToken);
            if (exists)
            {
                continue;
            }

            var header = new TargetYear { Id = Guid.CreateVersion7(backdated), OrganizationId = organizationId, Year = year, Metric = TargetMetric.CollectedRevenue, CreatedAt = backdated };
            context.TargetYears.Add(header);
            for (var month = 1; month <= 12; month++)
            {
                var amount = year == today.Year ? _currentYear[month - 1] : _currentYear[month - 1] - 20000m;
                var changed = year == today.Year && month == today.Month;
                var initial = changed ? amount + ChangedBy : amount;

                context.Targets.Add(new Target
                {
                    Id = Guid.CreateVersion7(backdated),
                    OrganizationId = organizationId,
                    TargetYearId = header.Id,
                    Month = new DateOnly(year, month, 1),
                    Amount = amount,
                    CreatedAt = backdated,
                });
                context.EventLogs.Add(History(organization, header.Id, year, month, TargetEventType.TargetSet, null, initial, backdated));
                if (changed)
                {
                    context.EventLogs.Add(History(organization, header.Id, year, month, TargetEventType.TargetChanged, initial, amount, now));
                }
            }
        }
    }

    private static EventLog History(DemoOrganization organization, Guid headerId, int year, int month, TargetEventType type, decimal? oldAmount, decimal? newAmount, DateTimeOffset at) =>
        new()
        {
            Id = Guid.CreateVersion7(at),
            OrganizationId = organization.Organization.Id,
            EntityType = TargetEventWriter.EntityType,
            EntityId = headerId,
            Event = type.ToString(),
            ActorUserId = organization.Owner.Id,
            Detail = TargetEventWriter.DetailOf(year, month),
            Payload = TargetEventWriter.BuildPayload(oldAmount, newAmount),
            CreatedAt = at,
        };

    private static DateTimeOffset LocalNoon(DateOnly day, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
    }
}
