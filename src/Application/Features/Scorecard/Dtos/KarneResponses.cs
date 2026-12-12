namespace CompanyScorecard.Application.Features.Scorecard.Dtos;

/// <summary>The Karne of one period (API contract of plan 0008). Money is TRY excluding VAT, sent as numbers.</summary>
public sealed record KarneResponse(
    KarnePeriodResponse Period,
    int QuoteCount,
    KarneOpenResponse Open,
    KarneTotalResponse Won,
    KarneTotalResponse Lost,
    KarneTotalResponse Abandoned,
    int? WinRatePercent,
    KarneYearResponse Year,
    KarneCashFlowResponse? CashFlow,
    KarneOverdueResponse Overdue,
    KarneTargetResponse? Target);

public sealed record KarnePeriodResponse(string Key, string Label, DateOnly From, DateOnly To);

public sealed record KarneTotalResponse(int Count, decimal Amount);

public sealed record KarneAgingBucketResponse(string Bucket, int Count, decimal Amount);

public sealed record KarneOpenResponse(int Count, decimal Amount, int ExpiredCount, IReadOnlyList<KarneAgingBucketResponse> Aging);

/// <summary><c>WonAmount</c> is null for a month that has not come yet (no bar).</summary>
public sealed record KarneMonthResponse(int Month, decimal? WonAmount);

public sealed record KarneYearResponse(int Year, int WonCount, IReadOnlyList<KarneMonthResponse> Months);

/// <summary>
/// Gelir − gider of the period (spec 0015, cash basis, TRY excluding VAT). Null for a role outside
/// <c>RoleSets.CashFlowReaders</c>: its figures are never computed or sent. <c>Note</c> is NEGATIVE, NO_MOVEMENT, NO_EXPENSE_YET or null.
/// </summary>
public sealed record KarneCashFlowResponse(decimal Collected, decimal PaidExpenses, decimal Result, string? Note);

/// <summary>
/// Geciken tahsilat as of today, the same for every period. <c>Scope</c> is ORGANIZATION or OWN_JOBS (Sales); <c>Note</c> is
/// NONE_OVERDUE, NO_INVOICE_YET or null; <c>OldestDays</c> is null when nothing is overdue.
/// </summary>
public sealed record KarneOverdueResponse(decimal Amount, int InvoiceCount, int JobCount, int? OldestDays, string? Note, string Scope);

/// <summary>
/// Hedefe göre durum of the period (spec 0016, requirement 9). Null for a role outside <c>RoleSets.TargetReaders</c>: its target queries never run.
/// <c>Amount</c> is the sum of the period's months that have a target (null when none has); <c>Collected</c> is the same figure as
/// <c>cashFlow.collected</c>; <c>State</c> is BELOW, REACHED, EXCEEDED, NO_TARGET or ZERO_TARGET; <c>Remaining</c> is set when BELOW or REACHED,
/// <c>ExceededBy</c> when EXCEEDED; <c>MonthsWithoutTarget</c> lists the period's month numbers (1–12) without a target.
/// </summary>
public sealed record KarneTargetResponse(
    decimal? Amount,
    decimal Collected,
    int? Percent,
    decimal? Remaining,
    decimal? ExceededBy,
    string State,
    int DaysLeft,
    bool ChangedDuringPeriod,
    IReadOnlyList<int> MonthsWithoutTarget);
