using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Quotes.Dtos;

public sealed record QuoteCustomerResponse(Guid Id, string Title);

public sealed record PersonResponse(Guid Id, string FullName);

/// <summary>One row of the pipeline list (API contract of plan 0006).</summary>
public sealed record QuoteListItemResponse(
    Guid Id,
    string Number,
    string Title,
    QuoteCustomerResponse Customer,
    PersonResponse Responsible,
    int CurrentRevision,
    decimal Amount,
    QuoteStatus Status,
    int? AgeDays,
    bool IsExpired,
    DateOnly ValidUntil,
    DateTimeOffset LastChangedAt,
    uint Version,
    LostReason? LostReason);

public sealed record QuoteRevisionResponse(
    int Number,
    decimal Amount,
    DateOnly ValidUntil,
    string? ScopeNote,
    string? ChangeNote,
    DateTimeOffset CreatedAt,
    PersonResponse CreatedBy,
    bool IsCurrent);

/// <summary>A quote with its full revision chain: the list item's fields plus the details.</summary>
public sealed record QuoteDetailResponse(
    Guid Id,
    string Number,
    string Title,
    QuoteCustomerResponse Customer,
    PersonResponse Responsible,
    int CurrentRevision,
    decimal Amount,
    QuoteStatus Status,
    int? AgeDays,
    bool IsExpired,
    DateOnly ValidUntil,
    DateTimeOffset LastChangedAt,
    uint Version,
    string? ScopeNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? ClosedAt,
    PersonResponse? ClosedBy,
    LostReason? LostReason,
    string? LostNote,
    decimal? ContractAmount,
    JobQuoteResponse? Job,
    IReadOnlyList<QuoteRevisionResponse> Revisions);

/// <summary><c>Count</c> and <c>TotalAmount</c> cover every quote matching the filter, not only this page (AC-8).</summary>
public sealed record QuoteListResponse(
    IReadOnlyList<QuoteListItemResponse> Items,
    int Index,
    int Size,
    int Count,
    int Pages,
    bool HasPrevious,
    bool HasNext,
    decimal TotalAmount);
