namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>
/// The instants and dates one Karne aggregate is cut by (all from the organization's local midnights).
/// <see cref="MonthStarts"/> holds 13 instants: the start of each month of the period's year and of the next January.
/// The period always lies inside that year.
/// </summary>
public sealed record AggregateWindow(
    DateOnly Today,
    DateTimeOffset YoungFrom,
    DateTimeOffset MiddleFrom,
    DateTimeOffset PeriodFrom,
    DateTimeOffset PeriodToExclusive,
    IReadOnlyList<DateTimeOffset> MonthStarts);

public sealed record AmountTotal(int Count, decimal Amount)
{
    public static AmountTotal Empty { get; } = new(0, 0m);
}

/// <summary>Every quote figure of the Karne, summed in the database (T-3); nothing is materialized or added in .NET.</summary>
public sealed record QuoteAggregate(
    AmountTotal Open,
    AmountTotal Young,
    AmountTotal Middle,
    AmountTotal Old,
    int ExpiredCount,
    AmountTotal Won,
    AmountTotal Lost,
    AmountTotal Abandoned,
    int YearWonCount,
    IReadOnlyList<decimal> MonthlyWon,
    int QuoteCount);

/// <summary>Gelir − gider inputs for a period: non-cancelled collections and Ödendi expenses (counts and sums), and whether the organization has any expense at all.</summary>
public sealed record CashFlowAggregate(AmountTotal Collected, AmountTotal Paid, bool AnyExpense);

/// <summary>Geciken tahsilat inputs as of a day: remaining amount, overdue invoices, distinct jobs, the oldest due date, and whether the caller's scope has any invoice at all (cancelled included).</summary>
public sealed record OverdueAggregate(decimal Amount, int InvoiceCount, int JobCount, DateOnly? OldestDue, bool AnyInvoice);

/// <summary>The target band inputs of a period (spec 0016): month number → target of the period's months that have one, and whether any of them was set, changed or cleared since the period began.</summary>
public sealed record TargetBandAggregate(IReadOnlyDictionary<int, decimal> TargetByMonth, bool ChangedDuringPeriod);

/// <summary>Scorecard figures of the current organization only (tenant filter in Persistence). Read-only.</summary>
public interface IScorecardRepository
{
    Task<QuoteAggregate> GetQuoteAggregateAsync(AggregateWindow window, CancellationToken cancellationToken);

    /// <summary>Collections dated in [from, to] (not cancelled) and Ödendi expenses paid in [from, to].</summary>
    Task<CashFlowAggregate> GetCashFlowAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Overdue invoices as of <paramref name="today"/>; <paramref name="onlyResponsibleId"/> narrows to the jobs of one responsible (Sales scope), null = whole organization.</summary>
    Task<OverdueAggregate> GetOverdueAsync(DateOnly today, Guid? onlyResponsibleId, CancellationToken cancellationToken);

    /// <summary>
    /// The collected-revenue targets of the months in [from, to] (one calendar year) and whether a target history record of those months was written at or
    /// after <paramref name="changedFrom"/> (the period's first local midnight).
    /// </summary>
    Task<TargetBandAggregate> GetTargetBandAsync(DateOnly from, DateOnly to, DateTimeOffset changedFrom, CancellationToken cancellationToken);
}
