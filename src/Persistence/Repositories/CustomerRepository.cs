using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using NArchitecture.Core.Persistence.Paging;

namespace CompanyScorecard.Persistence.Repositories;

public class CustomerRepository(ScorecardDbContext context) : ICustomerRepository
{
    public Task<IPaginate<Customer>> GetListAsync(int index, int size, CancellationToken cancellationToken) =>
        context.Customers
            .AsNoTracking()
            .OrderBy(c => c.Title)
            .ThenBy(c => c.Id)
            .ToPaginateAsync(index, size, cancellationToken: cancellationToken);

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Customers.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task AddAsync(Customer customer, CancellationToken cancellationToken) =>
        await context.Customers.AddAsync(customer, cancellationToken);

    // CA1304/CA1311 do not apply: inside the query expression ToLower() is translated to PostgreSQL lower() and
    // never runs in .NET, so no .NET culture is involved; the case folding is the turkish_icu collation's.
#pragma warning disable CA1304, CA1311
    public Task<bool> TitleExistsAsync(string title, Guid? excludeId, CancellationToken cancellationToken)
    {
        // The same expression as the unique index ux_customers_organization_id_title_tr, so the rule
        // and the index agree: lower(title COLLATE turkish_icu) folds İ/i and I/ı (AC-3).
        return context.Customers.AnyAsync(
            c => EF.Functions.Collate(c.Title, ScorecardDbContext.TurkishCollation).ToLower()
                    == EF.Functions.Collate(title, ScorecardDbContext.TurkishCollation).ToLower()
                && (excludeId == null || c.Id != excludeId),
            cancellationToken);
    }

#pragma warning restore CA1304, CA1311

    public Task<bool> HasQuotesAsync(Guid customerId, CancellationToken cancellationToken) =>
        context.Quotes.AnyAsync(q => q.CustomerId == customerId, cancellationToken);

    public void Remove(Customer customer) => context.Customers.Remove(customer);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
