using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class QuoteRepository(ScorecardDbContext context) : IQuoteRepository
{
    private static readonly QuoteStatus[] _openStatuses = [QuoteStatus.Draft, QuoteStatus.Sent, QuoteStatus.RevisedSent];
    private static readonly QuoteStatus[] _closedStatuses = [QuoteStatus.Won, QuoteStatus.Lost, QuoteStatus.Abandoned];

    // Fail-closed: the quote is loaded through the tenant-filtered Customers, so a missing Quote filter still
    // cannot hand out another organization's quote (defense in depth; review 0006 R1 M-1).
    public Task<Quote?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        (from quote in context.Quotes
         join customer in context.Customers on quote.CustomerId equals customer.Id
         where quote.Id == id
         select quote).SingleOrDefaultAsync(cancellationToken);

    public Task<QuoteView?> GetViewByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Views(context.Quotes.AsNoTracking().Where(q => q.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<QuoteView?> GetViewByNumberAsync(string number, CancellationToken cancellationToken) =>
        Views(context.Quotes.AsNoTracking().Where(q => q.Number == number)).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<RevisionView>> GetRevisionViewsAsync(Guid quoteId, CancellationToken cancellationToken) =>
        await (from revision in context.QuoteRevisions.AsNoTracking()
               join user in context.Users on revision.CreatedByUserId equals user.Id
               where revision.QuoteId == quoteId
               orderby revision.Number
               select new RevisionView(revision, user.FullName))
            .ToListAsync(cancellationToken);

    // CA1304/CA1311 do not apply: inside the query expressions ToLower() is translated to PostgreSQL lower() and
    // never runs in .NET, so no .NET culture is involved; the case folding is the turkish_icu collation's.
#pragma warning disable CA1304, CA1311
    public async Task<QuoteListPage> GetListAsync(QuoteListFilter filter, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        var query =
            from quote in context.Quotes.AsNoTracking()
            join customer in context.Customers on quote.CustomerId equals customer.Id
            join responsible in context.Users on quote.ResponsibleUserId equals responsible.Id
            join closedBy in context.Users on quote.ClosedByUserId equals closedBy.Id into closers
            from closer in closers.DefaultIfEmpty()
            select new { quote, CustomerTitle = customer.Title, ResponsibleName = responsible.FullName, ClosedByName = closer.FullName };

        query = filter.Status switch
        {
            QuoteStatusFilter.Open => query.Where(row => _openStatuses.Contains(row.quote.Status)),
            QuoteStatusFilter.Closed => query.Where(row => _closedStatuses.Contains(row.quote.Status)),
            _ => query,
        };

        if (filter.ResponsibleId is { } responsibleId)
        {
            query = query.Where(row => row.quote.ResponsibleUserId == responsibleId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // Turkish case-insensitive search (AC-8): lower(x COLLATE turkish_icu) on both sides folds İ/i and I/ı.
            // A nondeterministic collation would be cleaner but PostgreSQL 17 refuses LIKE on those (18+ only).
            var search = filter.Search;
            query = query.Where(row =>
                EF.Functions.Collate(row.quote.Title, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower())
                || EF.Functions.Collate(row.quote.Number, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower())
                || EF.Functions.Collate(row.CustomerTitle, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower()));
        }

        // Count and total over every matching quote, computed in SQL (T-3), not over the page.
        var count = await query.CountAsync(cancellationToken);
        var total = await query.SumAsync(row => row.quote.Amount, cancellationToken);
        var items = await query
            .OrderByDescending(row => row.quote.LastChangedAt)
            .ThenByDescending(row => row.quote.Id)
            .Skip(pageIndex * pageSize)
            .Take(pageSize)
            .Select(row => new QuoteView(row.quote, row.CustomerTitle, row.ResponsibleName, row.ClosedByName))
            .ToListAsync(cancellationToken);

        return new QuoteListPage(items, count, total);
    }

#pragma warning restore CA1304, CA1311

    public async Task AddAsync(Quote quote, CancellationToken cancellationToken) =>
        await context.Quotes.AddAsync(quote, cancellationToken);

    public async Task AddRevisionAsync(QuoteRevision revision, CancellationToken cancellationToken) =>
        await context.QuoteRevisions.AddAsync(revision, cancellationToken);

    public void ExpectVersion(Quote quote, uint version)
    {
        var entry = context.Entry(quote);
        entry.Property(q => q.Version).OriginalValue = version;

        // Always write the quote row, so a stale version is detected even when no value changed.
        entry.Property(q => q.LastChangedAt).IsModified = true;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    private IQueryable<QuoteView> Views(IQueryable<Quote> quotes) =>
        from quote in quotes
        join customer in context.Customers on quote.CustomerId equals customer.Id
        join responsible in context.Users on quote.ResponsibleUserId equals responsible.Id
        join closedBy in context.Users on quote.ClosedByUserId equals closedBy.Id into closers
        from closer in closers.DefaultIfEmpty()
        select new QuoteView(quote, customer.Title, responsible.FullName, closer.FullName);
}
