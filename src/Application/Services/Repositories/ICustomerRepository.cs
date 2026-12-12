using CompanyScorecard.Domain.Entities;
using NArchitecture.Core.Persistence.Paging;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>Customers of the current organization only (tenant filter and insert stamping in Persistence).</summary>
public interface ICustomerRepository
{
    Task<IPaginate<Customer>> GetListAsync(int index, int size, CancellationToken cancellationToken);

    Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(Customer customer, CancellationToken cancellationToken);

    /// <summary>
    /// Another customer of this organization has the same title, ignoring Turkish letter case
    /// (İ/i, I/ı) — the rule behind the unique index. <paramref name="excludeId"/> skips the customer being edited.
    /// </summary>
    Task<bool> TitleExistsAsync(string title, Guid? excludeId, CancellationToken cancellationToken);

    Task<bool> HasQuotesAsync(Guid customerId, CancellationToken cancellationToken);

    void Remove(Customer customer);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
