using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class TargetRepository(ScorecardDbContext context) : ITargetRepository
{
    public Task<TargetYear?> GetYearAsync(int year, CancellationToken cancellationToken) =>
        context.TargetYears.AsNoTracking().SingleOrDefaultAsync(t => t.Year == year && t.Metric == TargetMetric.CollectedRevenue, cancellationToken);

    public Task<TargetYear?> GetYearForUpdateAsync(int year, CancellationToken cancellationToken) =>
        context.TargetYears.SingleOrDefaultAsync(t => t.Year == year && t.Metric == TargetMetric.CollectedRevenue, cancellationToken);

    public async Task<IReadOnlyList<Target>> GetTargetsAsync(Guid targetYearId, CancellationToken cancellationToken) =>
        await context.Targets.AsNoTracking().Where(t => t.TargetYearId == targetYearId).OrderBy(t => t.Month).ToListAsync(cancellationToken);

    public Task<List<Target>> GetTargetsForUpdateAsync(Guid targetYearId, CancellationToken cancellationToken) =>
        context.Targets.Where(t => t.TargetYearId == targetYearId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<(int Year, int Month), decimal>> GetMonthlyCollectedAsync(int fromYear, int toYear, CancellationToken cancellationToken)
    {
        // The Karne's predicate (ScorecardRepository.GetCashFlowAsync): non-cancelled collections by their local collection date; summed in the database.
        var from = new DateOnly(fromYear, 1, 1);
        var to = new DateOnly(toYear, 12, 31);
        var rows = await context.Collections.AsNoTracking()
            .Where(c => c.CancelledAt == null && c.CollectionDate >= from && c.CollectionDate <= to)
            .GroupBy(c => new { c.CollectionDate.Year, c.CollectionDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Amount = g.Sum(c => c.Amount) })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => (r.Year, r.Month), r => r.Amount);
    }

    public async Task AddYearAsync(TargetYear year, CancellationToken cancellationToken) =>
        await context.TargetYears.AddAsync(year, cancellationToken);

    public async Task AddTargetAsync(Target target, CancellationToken cancellationToken) =>
        await context.Targets.AddAsync(target, cancellationToken);

    public void RemoveTarget(Target target) => context.Targets.Remove(target);

    public void ExpectVersion(TargetYear year, uint version)
    {
        var entry = context.Entry(year);
        entry.Property(t => t.Version).OriginalValue = version;

        // Always write the header row, so a stale version is detected whatever else changed.
        entry.Property(t => t.UpdatedAt).IsModified = true;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
