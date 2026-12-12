using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>Which quotes the pipeline shows: open = DRAFT, SENT, REVISED_SENT; closed = WON, LOST, ABANDONED.</summary>
public enum QuoteStatusFilter
{
    Open = 1,
    Closed = 2,
    All = 3,
}

public sealed record QuoteListFilter(QuoteStatusFilter Status, Guid? ResponsibleId, string? Search);

/// <summary>A quote with the names the API shows next to it (read-only projection).</summary>
public sealed record QuoteView(Quote Quote, string CustomerTitle, string ResponsibleName, string? ClosedByName);

public sealed record RevisionView(QuoteRevision Revision, string CreatedByName);

/// <summary><see cref="Count"/> and <see cref="TotalAmount"/> cover every quote matching the filter, not only the page (AC-8).</summary>
public sealed record QuoteListPage(IReadOnlyList<QuoteView> Items, int Count, decimal TotalAmount);

/// <summary>
/// Quotes and their revisions of the current organization only (tenant filter and insert stamping in
/// Persistence). Revisions are added and read, never changed or removed (BR-3).
/// </summary>
public interface IQuoteRepository
{
    /// <summary>The tracked quote, for a write.</summary>
    Task<Quote?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<QuoteView?> GetViewByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<QuoteView?> GetViewByNumberAsync(string number, CancellationToken cancellationToken);

    /// <summary>Revisions R0… in order; a draft has none yet (its R0 is the quote row).</summary>
    Task<IReadOnlyList<RevisionView>> GetRevisionViewsAsync(Guid quoteId, CancellationToken cancellationToken);

    Task<QuoteListPage> GetListAsync(QuoteListFilter filter, int pageIndex, int pageSize, CancellationToken cancellationToken);

    Task AddAsync(Quote quote, CancellationToken cancellationToken);

    Task AddRevisionAsync(QuoteRevision revision, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the pending save a conditional write: it succeeds only if the quote still has
    /// <paramref name="version"/> (optimistic concurrency, AC-7), and always updates the quote row.
    /// </summary>
    void ExpectVersion(Quote quote, uint version);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
