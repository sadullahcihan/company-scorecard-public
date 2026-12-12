namespace CompanyScorecard.Application.Features.Targets;

/// <summary>
/// One month of Hedefler (API contract of plan 0016). <c>Target</c> null = no target; <c>Collected</c> null = the month has not begun;
/// <c>Difference</c> and <c>Percent</c> are null when either is missing (or the target is ₺0); <c>PreviousYearCollected</c> is the
/// same month of the previous year.
/// </summary>
public sealed record TargetMonthResponse(
    int Month,
    decimal? Target,
    decimal? Collected,
    decimal? Difference,
    int? Percent,
    bool InProgress,
    decimal PreviousYearCollected);

/// <summary>A quarter: the sums of its months, with the same null rules as <see cref="TargetMonthResponse"/>.</summary>
public sealed record TargetQuarterResponse(
    int Quarter,
    decimal? Target,
    decimal? Collected,
    decimal? Difference,
    int? Percent,
    bool InProgress,
    decimal PreviousYearCollected);

/// <summary>
/// The year: <c>Target</c> is the sum of the months that have one; <c>Collected</c> null when no month has begun; <c>Difference</c> (Yıl toplamı's
/// Fark, plan 0016 A-1) null when either is missing.
/// </summary>
public sealed record TargetTotalsResponse(decimal? Target, decimal? Collected, decimal? Difference, int? Percent, decimal PreviousYearCollected);

/// <summary>One changed month of a save: <c>Old</c> / <c>New</c> null = no target; <c>AfterMonthStart</c> = recorded on or after the month's first day (organization time zone).</summary>
public sealed record TargetChangeResponse(int Month, decimal? Old, decimal? New, bool AfterMonthStart);

/// <summary>The changes of one save, grouped by the instant they were recorded; the actor's name is kept whatever the user's status became.</summary>
public sealed record TargetHistoryGroupResponse(DateTimeOffset SavedAt, string? ActorName, IReadOnlyList<TargetChangeResponse> Changes);

/// <summary>
/// The Hedefler screen of one year. <c>Version</c> null = no target was ever saved for the year; <c>ChangedMonths</c> is empty on a read and
/// on a save that changed nothing ("Değişiklik yok.").
/// </summary>
public sealed record TargetYearResponse(
    int Year,
    IReadOnlyList<int> Years,
    bool CanEdit,
    uint? Version,
    int MonthsWithTarget,
    TargetTotalsResponse Totals,
    IReadOnlyList<TargetMonthResponse> Months,
    IReadOnlyList<TargetQuarterResponse> Quarters,
    IReadOnlyList<TargetHistoryGroupResponse> History,
    IReadOnlyList<int> ChangedMonths);
