using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class JobRepository(ScorecardDbContext context) : IJobRepository
{
    // Fail-closed: the job is loaded through the tenant-filtered Customers, so a missing Job filter still cannot hand out
    // another organization's job (defense in depth, as QuoteRepository).
    public Task<Job?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        (from job in context.Jobs
         join customer in context.Customers on job.CustomerId equals customer.Id
         where job.Id == id
         select job).SingleOrDefaultAsync(cancellationToken);

    public Task<JobView?> GetViewByIdAsync(Guid id, Guid? onlyResponsibleId, CancellationToken cancellationToken) =>
        Views(Scoped(context.Jobs.AsNoTracking(), onlyResponsibleId).Where(j => j.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<JobView?> GetViewByNumberAsync(string number, Guid? onlyResponsibleId, CancellationToken cancellationToken) =>
        Views(Scoped(context.Jobs.AsNoTracking(), onlyResponsibleId).Where(j => j.Number == number)).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsAsync(Guid id, Guid? onlyResponsibleId, CancellationToken cancellationToken) =>
        (from job in Scoped(context.Jobs.AsNoTracking(), onlyResponsibleId)
         join customer in context.Customers on job.CustomerId equals customer.Id
         where job.Id == id
         select job.Id).AnyAsync(cancellationToken);

    public async Task<IReadOnlyList<JobOption>> GetOptionsAsync(Guid? onlyResponsibleId, CancellationToken cancellationToken) =>
        await (from job in Scoped(context.Jobs.AsNoTracking(), onlyResponsibleId)
               join customer in context.Customers on job.CustomerId equals customer.Id
               orderby job.Number
               select new JobOption(job.Id, job.Number, job.Title))
            .ToListAsync(cancellationToken);

    public Task<JobLink?> GetLinkByQuoteIdAsync(Guid quoteId, Guid? onlyResponsibleId, CancellationToken cancellationToken) =>
        (from job in Scoped(context.Jobs.AsNoTracking(), onlyResponsibleId)
         join customer in context.Customers on job.CustomerId equals customer.Id
         where job.QuoteId == quoteId
         select new JobLink(job.Id, job.Number)).SingleOrDefaultAsync(cancellationToken);

    public Task<List<PlanItem>> GetPlanItemsAsync(Guid jobId, CancellationToken cancellationToken) =>
        context.PlanItems.Where(p => p.JobId == jobId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InvoicedItem>> GetInvoicedItemsAsync(Guid jobId, CancellationToken cancellationToken) =>
        await context.Invoices.AsNoTracking()
            .Where(i => i.JobId == jobId)
            .GroupBy(i => i.PlanItemId)
            .Select(g => new InvoicedItem(g.Key, g.Any(i => i.CancelledAt == null)))
            .ToListAsync(cancellationToken);

    public async Task AddPlanItemAsync(PlanItem item, CancellationToken cancellationToken) =>
        await context.PlanItems.AddAsync(item, cancellationToken);

    public void RemovePlanItem(PlanItem item) => context.PlanItems.Remove(item);

    public Task<PlanItem?> GetPlanItemAsync(Guid jobId, Guid planItemId, CancellationToken cancellationToken) =>
        context.PlanItems.Where(p => p.JobId == jobId && p.Id == planItemId).SingleOrDefaultAsync(cancellationToken);

    public async Task<uint?> GetCurrentVersionAsync(Guid jobId, CancellationToken cancellationToken) =>
        await context.Jobs.AsNoTracking().Where(j => j.Id == jobId).Select(j => (uint?)j.Version).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> HasActiveInvoiceAsync(Guid planItemId, CancellationToken cancellationToken) =>
        context.Invoices.AnyAsync(i => i.PlanItemId == planItemId && i.CancelledAt == null, cancellationToken);

    // CA1304/CA1311: ToLower() inside the expression is translated to PostgreSQL lower(), never run in .NET; the folding is the
    // turkish_icu collation's, the same expression as the unique index on invoices (T-14).
#pragma warning disable CA1304, CA1311
    public Task<bool> InvoiceNumberExistsAsync(string number, CancellationToken cancellationToken) =>
        context.Invoices.AnyAsync(
            i => EF.Functions.Collate(i.Number, ScorecardDbContext.TurkishCollation).ToLower()
                == EF.Functions.Collate(number, ScorecardDbContext.TurkishCollation).ToLower(),
            cancellationToken);
#pragma warning restore CA1304, CA1311

    public async Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken) =>
        await context.Invoices.AddAsync(invoice, cancellationToken);

    public Task<Invoice?> GetInvoiceAsync(Guid jobId, Guid invoiceId, CancellationToken cancellationToken) =>
        context.Invoices.Where(i => i.JobId == jobId && i.Id == invoiceId).SingleOrDefaultAsync(cancellationToken);

    public async Task<decimal> GetCollectedAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        await context.Collections.Where(c => c.InvoiceId == invoiceId && c.CancelledAt == null).SumAsync(c => (decimal?)c.Amount, cancellationToken) ?? 0m;

    public Task<bool> HasActiveCollectionAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        context.Collections.AnyAsync(c => c.InvoiceId == invoiceId && c.CancelledAt == null, cancellationToken);

    public async Task AddCollectionAsync(Collection collection, CancellationToken cancellationToken) =>
        await context.Collections.AddAsync(collection, cancellationToken);

    public Task<Collection?> GetCollectionAsync(Guid jobId, Guid collectionId, CancellationToken cancellationToken) =>
        context.Collections.Where(c => c.JobId == jobId && c.Id == collectionId).SingleOrDefaultAsync(cancellationToken);

    public async Task<JobFacts> GetFactsAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var items = await context.PlanItems.AsNoTracking().Where(p => p.JobId == jobId).ToListAsync(cancellationToken);
        var invoices = await (from invoice in context.Invoices.AsNoTracking()
                              join creator in context.Users on invoice.CreatedByUserId equals creator.Id
                              join canceller in context.Users on invoice.CancelledByUserId equals (Guid?)canceller.Id into cancellers
                              from cancelledBy in cancellers.DefaultIfEmpty()
                              where invoice.JobId == jobId
                              select new InvoiceRow(invoice, creator.FullName, cancelledBy.FullName))
            .ToListAsync(cancellationToken);
        var collections = await (from collection in context.Collections.AsNoTracking()
                                 join creator in context.Users on collection.CreatedByUserId equals creator.Id
                                 join canceller in context.Users on collection.CancelledByUserId equals (Guid?)canceller.Id into cancellers
                                 from cancelledBy in cancellers.DefaultIfEmpty()
                                 where collection.JobId == jobId
                                 select new CollectionRow(collection, creator.FullName, cancelledBy.FullName))
            .ToListAsync(cancellationToken);
        return new JobFacts(items, invoices, collections);
    }

    // CA1304/CA1311 do not apply: inside the query expressions ToLower() is translated to PostgreSQL lower() and
    // never runs in .NET, so no .NET culture is involved; the case folding is the turkish_icu collation's (T-14).
#pragma warning disable CA1304, CA1311
    public async Task<JobListPage> GetListAsync(JobListFilter filter, DateOnly today, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        // Every figure is a correlated aggregate over the stored facts (T-3: nothing is summed client-side). Active facts only:
        // cancelled_at IS NULL. The same rules live in Domain (JobFigures, PlanItemStates, Overdue) for the detail; a test
        // asserts both agree.
        var rows =
            from job in Scoped(context.Jobs.AsNoTracking(), filter.OnlyResponsibleId)
            join customer in context.Customers on job.CustomerId equals customer.Id
            join responsible in context.Users on job.ResponsibleUserId equals responsible.Id
            join quote in context.Quotes on job.QuoteId equals quote.Id
            let invoiced = context.Invoices.Where(i => i.JobId == job.Id && i.CancelledAt == null).Sum(i => (decimal?)i.Amount) ?? 0m
            let collected = context.Collections.Where(c => c.JobId == job.Id && c.CancelledAt == null).Sum(c => (decimal?)c.Amount) ?? 0m
            let overdue = (from i in context.Invoices
                           where i.JobId == job.Id && i.CancelledAt == null && i.DueDate < today
                           let paid = context.Collections.Where(c => c.InvoiceId == i.Id && c.CancelledAt == null).Sum(c => (decimal?)c.Amount) ?? 0m
                           where i.Amount > paid
                           select i.Amount - paid).Sum(remaining => (decimal?)remaining) ?? 0m
            let planAmount = context.PlanItems.Where(p => p.JobId == job.Id).Sum(p => (decimal?)p.Amount) ?? 0m
            let hasPlan = context.PlanItems.Any(p => p.JobId == job.Id)
            let allCollected = !context.PlanItems.Any(p => p.JobId == job.Id
                && !context.Invoices.Any(i => i.PlanItemId == p.Id && i.CancelledAt == null
                    && i.Amount <= (context.Collections.Where(c => c.InvoiceId == i.Id && c.CancelledAt == null).Sum(c => (decimal?)c.Amount) ?? 0m)))
            select new
            {
                job,
                CustomerTitle = customer.Title,
                ResponsibleName = responsible.FullName,
                QuoteNumber = quote.Number,
                invoiced,
                collected,
                overdue,
                hasPlan,
                IsCompleted = hasPlan && planAmount == job.ContractAmount && allCollected,
            };

        rows = filter.Status switch
        {
            JobStatusFilter.Open => rows.Where(row => !row.IsCompleted),
            JobStatusFilter.Closed => rows.Where(row => row.IsCompleted),
            _ => rows,
        };

        if (filter.ResponsibleId is { } responsibleId)
        {
            rows = rows.Where(row => row.job.ResponsibleUserId == responsibleId);
        }

        if (filter.OverdueOnly)
        {
            rows = rows.Where(row => row.overdue > 0m);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // Turkish case-insensitive search: lower(x COLLATE turkish_icu) on both sides folds İ/i and I/ı (T-14). Title, job
            // number, customer and invoice number (every invoice of the job, cancelled ones included: their numbers stay reserved).
            var search = filter.Search;

            // The job number is stored ASCII upper-case (IS-003) while the UI shows İŞ-003: Turkish lower-casing would turn
            // the I of "IS" into a dotless ı and miss a typed "is-003", so the number is matched on its own ASCII form.
            var numberSearch = filter.Search.ToUpperInvariant().Replace('İ', 'I').Replace('Ş', 'S');

            // Only a term that looks like a number (a digit in it, or an IS-/İŞ- prefix) is matched against the job number: a bare
            // "i", "s" or "iş" would otherwise hit the "IS" of every job.
            var matchNumber = numberSearch.Any(char.IsDigit) || numberSearch.StartsWith("IS-", StringComparison.Ordinal);
            rows = rows.Where(row =>
                EF.Functions.Collate(row.job.Title, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower())
                || (matchNumber && row.job.Number.Contains(numberSearch))
                || EF.Functions.Collate(row.CustomerTitle, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower())
                || context.Invoices.Any(i => i.JobId == row.job.Id
                    && EF.Functions.Collate(i.Number, ScorecardDbContext.TurkishCollation).ToLower()
                        .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower())));
        }

        // Count and totals over every matching job, computed in SQL (T-3), not over the page.
        var count = await rows.CountAsync(cancellationToken);
        var totals = await rows
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Contract = g.Sum(row => row.job.ContractAmount),
                Invoiced = g.Sum(row => row.invoiced),
                Collected = g.Sum(row => row.collected),
                Overdue = g.Sum(row => row.overdue),
                OverdueJobCount = g.Count(row => row.overdue > 0m),
            })
            .SingleOrDefaultAsync(cancellationToken);

        var page = await rows
            .OrderByDescending(row => row.job.LastChangedAt)
            .ThenByDescending(row => row.job.Id)
            .Skip(pageIndex * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = page
            .Select(row => new JobListRow(
                new JobView(row.job, row.CustomerTitle, row.ResponsibleName, row.QuoteNumber),
                row.invoiced,
                row.collected,
                row.overdue,
                row.hasPlan,
                row.IsCompleted))
            .ToList();
        return new JobListPage(items, count, new JobListTotals(totals?.Contract ?? 0m, totals?.Invoiced ?? 0m, totals?.Collected ?? 0m, totals?.Overdue ?? 0m, totals?.OverdueJobCount ?? 0));
    }

#pragma warning restore CA1304, CA1311

    public async Task AddAsync(Job job, CancellationToken cancellationToken) =>
        await context.Jobs.AddAsync(job, cancellationToken);

    public void ExpectVersion(Job job, uint version)
    {
        var entry = context.Entry(job);
        entry.Property(j => j.Version).OriginalValue = version;

        // Always write the job row, so a stale version is detected even when no value changed.
        entry.Property(j => j.LastChangedAt).IsModified = true;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    /// <summary>The Sales scope: only the jobs of one responsible user (null = no restriction).</summary>
    private static IQueryable<Job> Scoped(IQueryable<Job> jobs, Guid? onlyResponsibleId) =>
        onlyResponsibleId is { } responsibleId ? jobs.Where(j => j.ResponsibleUserId == responsibleId) : jobs;

    private IQueryable<JobView> Views(IQueryable<Job> jobs) =>
        from job in jobs
        join customer in context.Customers on job.CustomerId equals customer.Id
        join responsible in context.Users on job.ResponsibleUserId equals responsible.Id
        join quote in context.Quotes on job.QuoteId equals quote.Id
        select new JobView(job, customer.Title, responsible.FullName, quote.Number);
}
