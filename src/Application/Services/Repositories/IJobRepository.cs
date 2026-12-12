using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>Which jobs the list shows: open = ACTIVE, closed = COMPLETED.</summary>
public enum JobStatusFilter
{
    Open = 1,
    Closed = 2,
    All = 3,
}

/// <param name="OnlyResponsibleId">Sales scope: only the jobs this user is responsible for; null = every job of the organization.</param>
public sealed record JobListFilter(JobStatusFilter Status, Guid? ResponsibleId, bool OverdueOnly, string? Search, Guid? OnlyResponsibleId);

/// <summary>A job with the names the API shows next to it (read-only projection).</summary>
public sealed record JobView(Job Job, string CustomerTitle, string ResponsibleName, string QuoteNumber);

/// <summary>One list row: the job and its figures, all computed in SQL from the stored facts.</summary>
public sealed record JobListRow(JobView View, decimal Invoiced, decimal Collected, decimal Overdue, bool HasPlan, bool IsCompleted);

public sealed record JobListTotals(decimal ContractAmount, decimal Invoiced, decimal Collected, decimal Overdue, int OverdueJobCount);

/// <summary><see cref="Count"/> and <see cref="Totals"/> cover every job matching the filter, not only the page.</summary>
public sealed record JobListPage(IReadOnlyList<JobListRow> Items, int Count, JobListTotals Totals);

public sealed record InvoiceRow(Invoice Invoice, string CreatedByName, string? CancelledByName);

public sealed record CollectionRow(Collection Collection, string CreatedByName, string? CancelledByName);

/// <summary>Everything stored under one job: its plan items, invoices and collections (active and cancelled).</summary>
public sealed record JobFacts(IReadOnlyList<PlanItem> Items, IReadOnlyList<InvoiceRow> Invoices, IReadOnlyList<CollectionRow> Collections);

/// <param name="HasActiveInvoice">False when every invoice of the item was cancelled.</param>
public sealed record InvoicedItem(Guid PlanItemId, bool HasActiveInvoice);

public sealed record JobLink(Guid Id, string Number);

/// <summary>An entry of a job picker (spec 0010 links expenses to jobs through it).</summary>
public sealed record JobOption(Guid Id, string Number, string Title);

/// <summary>
/// Jobs of the current organization only (tenant filter and insert stamping in Persistence). Every read takes the Sales scope
/// (<c>onlyResponsibleId</c>); a job of another organization, or of a colleague for Sales, is simply not returned.
/// </summary>
public interface IJobRepository
{
    /// <summary>The tracked job, for a write (no Sales scope: only Owner and Finance write).</summary>
    Task<Job?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<JobView?> GetViewByIdAsync(Guid id, Guid? onlyResponsibleId, CancellationToken cancellationToken);

    Task<JobView?> GetViewByNumberAsync(string number, Guid? onlyResponsibleId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, Guid? onlyResponsibleId, CancellationToken cancellationToken);

    /// <summary><c>[{id, number, title}]</c> for a job picker, by number.</summary>
    Task<IReadOnlyList<JobOption>> GetOptionsAsync(Guid? onlyResponsibleId, CancellationToken cancellationToken);

    /// <summary>The job of a won quote, or null when it has none or the Sales scope hides it.</summary>
    Task<JobLink?> GetLinkByQuoteIdAsync(Guid quoteId, Guid? onlyResponsibleId, CancellationToken cancellationToken);

    /// <summary>The job's plan items, tracked, for a plan save.</summary>
    Task<List<PlanItem>> GetPlanItemsAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>The plan items of the job that have, or ever had, an invoice (cancelled ones count: they keep their history).</summary>
    Task<IReadOnlyList<InvoicedItem>> GetInvoicedItemsAsync(Guid jobId, CancellationToken cancellationToken);

    Task AddPlanItemAsync(PlanItem item, CancellationToken cancellationToken);

    /// <summary>A plan item of this job (another job's or organization's item is not found).</summary>
    Task<PlanItem?> GetPlanItemAsync(Guid jobId, Guid planItemId, CancellationToken cancellationToken);

    /// <summary>The job's version as the database has it now, read fresh (not the tracked entity); null when the job is gone.</summary>
    Task<uint?> GetCurrentVersionAsync(Guid jobId, CancellationToken cancellationToken);

    Task<bool> HasActiveInvoiceAsync(Guid planItemId, CancellationToken cancellationToken);

    /// <summary>True when the organization has used the number, ignoring Turkish letter case — cancelled invoices count (their numbers stay reserved).</summary>
    Task<bool> InvoiceNumberExistsAsync(string number, CancellationToken cancellationToken);

    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken);

    /// <summary>The tracked invoice of this job, for a collection or a cancellation.</summary>
    Task<Invoice?> GetInvoiceAsync(Guid jobId, Guid invoiceId, CancellationToken cancellationToken);

    /// <summary>The sum of the invoice's active collections, summed in SQL.</summary>
    Task<decimal> GetCollectedAsync(Guid invoiceId, CancellationToken cancellationToken);

    Task<bool> HasActiveCollectionAsync(Guid invoiceId, CancellationToken cancellationToken);

    Task AddCollectionAsync(Collection collection, CancellationToken cancellationToken);

    /// <summary>The tracked collection of this job, for a cancellation.</summary>
    Task<Collection?> GetCollectionAsync(Guid jobId, Guid collectionId, CancellationToken cancellationToken);

    void RemovePlanItem(PlanItem item);

    Task<JobFacts> GetFactsAsync(Guid jobId, CancellationToken cancellationToken);

    /// <param name="today">The organization's local date: an invoice is overdue when its due date is before it.</param>
    Task<JobListPage> GetListAsync(JobListFilter filter, DateOnly today, int pageIndex, int pageSize, CancellationToken cancellationToken);

    Task AddAsync(Job job, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the pending save a conditional write: it succeeds only if the job still has <paramref name="version"/>
    /// (optimistic concurrency), and always updates the job row.
    /// </summary>
    void ExpectVersion(Job job, uint version);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
