namespace CompanyScorecard.Application.Features.Expenses.Dtos;

/// <summary>The job of an expense; <c>Number</c> is the stored <c>IS-NNN</c> (the page shows İŞ-NNN).</summary>
public sealed record ExpenseJobResponse(Guid Id, string Number, string Title);

/// <summary>
/// One expense (API contract of plan 0010). <c>PaymentStatus</c> is <c>PAID</c> or <c>TO_PAY</c>; <c>IsOverdue</c> and
/// <c>OverdueDays</c> are computed from today in the organization's zone, never stored; <c>Version</c> is the row version for writes.
/// </summary>
public sealed record ExpenseItemResponse(
    Guid Id,
    DateOnly ExpenseDate,
    decimal Amount,
    Guid CategoryId,
    string CategoryName,
    string? Supplier,
    string? Note,
    ExpenseJobResponse? Job,
    string PaymentStatus,
    DateOnly? PaidOn,
    DateOnly? DueOn,
    bool IsOverdue,
    int? OverdueDays,
    uint Version);

public sealed record ExpensePeriodResponse(string Key, string Label, DateOnly? From, DateOnly? To);

public sealed record ExpenseCategoryTotalResponse(Guid CategoryId, string Name, int Count, decimal Amount);

/// <summary>The totals of the whole filtered set (same on every page), all summed in decimal by the server.</summary>
public sealed record ExpenseTotalsResponse(
    int Count,
    decimal Total,
    decimal Paid,
    decimal ToPay,
    decimal OverdueAmount,
    int OverdueCount,
    IReadOnlyList<ExpenseCategoryTotalResponse> ByCategory);

public sealed record ExpenseListResponse(
    ExpensePeriodResponse Period,
    IReadOnlyList<ExpenseItemResponse> Items,
    int Count,
    int Index,
    int Size,
    int Pages,
    bool HasPrevious,
    bool HasNext,
    ExpenseTotalsResponse Totals);

/// <summary>An entry of the job picker: <c>[{id, number, title}]</c>.</summary>
public sealed record ExpenseJobOptionResponse(Guid Id, string Number, string Title);
