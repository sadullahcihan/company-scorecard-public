using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>Targets of the current organization only (tenant filter in Persistence). The year's collections are read here with the same predicate as the Karne (plan R6).</summary>
public interface ITargetRepository
{
    /// <summary>The year's header, not tracked.</summary>
    Task<TargetYear?> GetYearAsync(int year, CancellationToken cancellationToken);

    /// <summary>The year's header, tracked, for a save.</summary>
    Task<TargetYear?> GetYearForUpdateAsync(int year, CancellationToken cancellationToken);

    /// <summary>The year's targets (one row per month that has one), not tracked.</summary>
    Task<IReadOnlyList<Target>> GetTargetsAsync(Guid targetYearId, CancellationToken cancellationToken);

    /// <summary>The year's targets, tracked, for a save.</summary>
    Task<List<Target>> GetTargetsForUpdateAsync(Guid targetYearId, CancellationToken cancellationToken);

    /// <summary>The non-cancelled collections of the years, summed per calendar month in one grouped query: (year, month) → amount.</summary>
    Task<IReadOnlyDictionary<(int Year, int Month), decimal>> GetMonthlyCollectedAsync(int fromYear, int toYear, CancellationToken cancellationToken);

    Task AddYearAsync(TargetYear year, CancellationToken cancellationToken);

    Task AddTargetAsync(Target target, CancellationToken cancellationToken);

    void RemoveTarget(Target target);

    /// <summary>Makes the save conditional on the version the caller read (xmin) and always writes the header row, so a stale version is detected whatever else changed.</summary>
    void ExpectVersion(TargetYear year, uint version);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
