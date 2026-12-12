using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Jobs.Dtos;

public sealed record JobQuoteResponse(Guid Id, string Number);

/// <summary>One row of İşler ve Gelir (API contract of plan 0009). All amounts are TRY excluding VAT, computed by the server.</summary>
public sealed record JobListItemResponse(
    Guid Id,
    string Number,
    string Title,
    QuoteCustomerResponse Customer,
    PersonResponse Responsible,
    JobQuoteResponse Quote,
    decimal ContractAmount,
    decimal InvoicedAmount,
    decimal CollectedAmount,
    decimal RemainingAmount,
    decimal OverdueAmount,
    bool HasOverdue,
    JobStatus Status,
    bool HasPlan,
    DateTimeOffset LastChangedAt);

public sealed record JobTotalsResponse(decimal ContractAmount, decimal InvoicedAmount, decimal CollectedAmount, decimal OverdueAmount, int OverdueJobCount);

/// <summary><c>Count</c> and <c>Totals</c> cover every job matching the filter, not only this page.</summary>
public sealed record JobListResponse(
    IReadOnlyList<JobListItemResponse> Items,
    int Index,
    int Size,
    int Count,
    int Pages,
    bool HasPrevious,
    bool HasNext,
    JobTotalsResponse Totals);

public sealed record CancellationResponse(DateTimeOffset At, PersonResponse By, string Reason);

public sealed record CollectionResponse(
    Guid Id,
    DateOnly Date,
    decimal Amount,
    string? Note,
    PersonResponse CreatedBy,
    CancellationResponse? Cancelled);

public sealed record InvoiceResponse(
    Guid Id,
    string Number,
    DateOnly InvoiceDate,
    decimal Amount,
    int PaymentTermDays,
    DateOnly DueDate,
    decimal CollectedAmount,
    decimal RemainingAmount,
    bool IsOverdue,
    int OverdueDays,
    PersonResponse CreatedBy,
    CancellationResponse? Cancelled,
    IReadOnlyList<CollectionResponse> Collections);

public sealed record PlanItemResponse(
    Guid Id,
    int Position,
    string Name,
    PlanItemType Type,
    DateOnly ExpectedDate,
    decimal Amount,
    PlanItemState State,
    bool IsPastExpectedDate,
    decimal CollectedAmount,
    decimal RemainingAmount,
    IReadOnlyList<InvoiceResponse> Invoices);

/// <summary>An event of the job's history; <c>By</c> null = "Sistem".</summary>
public sealed record JobHistoryResponse(string Event, string? Detail, DateTimeOffset At, PersonResponse? By);

/// <summary>A job with its plan, invoices, collections and latest history: the list item's fields plus the details.</summary>
public sealed record JobDetailResponse(
    Guid Id,
    string Number,
    string Title,
    QuoteCustomerResponse Customer,
    PersonResponse Responsible,
    JobQuoteResponse Quote,
    decimal ContractAmount,
    decimal InvoicedAmount,
    decimal CollectedAmount,
    decimal RemainingAmount,
    decimal OverdueAmount,
    bool HasOverdue,
    JobStatus Status,
    bool HasPlan,
    DateTimeOffset LastChangedAt,
    int PaymentTermDays,
    uint Version,
    decimal PlanAmount,
    decimal PlanDifference,
    IReadOnlyList<PlanItemResponse> PlanItems,
    IReadOnlyList<JobHistoryResponse> History);

public sealed record NextJobNumberResponse(string Number);
