using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>A category with the number of expenses that use it (all of them: Sales never sees this figure).</summary>
public sealed record ExpenseCategoryRow(ExpenseCategory Category, int ExpenseCount);

/// <summary>Expense categories of the current organization only (tenant filter and insert stamping in Persistence).</summary>
public interface IExpenseCategoryRepository
{
    /// <summary>Every category, by name (Turkish collation).</summary>
    Task<IReadOnlyList<ExpenseCategoryRow>> GetListAsync(CancellationToken cancellationToken);

    /// <summary>The tracked category, for a write.</summary>
    Task<ExpenseCategory?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Another category of this organization has the same name, ignoring Turkish letter case — the rule behind the unique index.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken);

    Task<bool> IsUsedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The category's version as the database has it now, read fresh (not the tracked entity); null when it is gone.</summary>
    Task<uint?> GetCurrentVersionAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(ExpenseCategory category, CancellationToken cancellationToken);

    void Remove(ExpenseCategory category);

    /// <summary>Makes the save conditional on the version the caller read (and writes the row even when no value changed).</summary>
    void ExpectVersion(ExpenseCategory category, uint version);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
