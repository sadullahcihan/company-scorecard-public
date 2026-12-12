using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>The job an expense is linked to, as the list shows it (number stored <c>IS-NNN</c>).</summary>
public sealed record ExpenseJobRef(Guid Id, string Number, string Title);

/// <summary>An expense with its category name and job, as read.</summary>
public sealed record ExpenseView(Expense Expense, string CategoryName, ExpenseJobRef? Job);

public enum ExpensePaymentFilter
{
    All,
    Paid,
    ToPay,
    Overdue,
}

public enum ExpenseJobFilterKind
{
    Any,
    General,
    One,
}

/// <summary>The list filter; <c>OnlyResponsibleId</c> is the Sales scope (the job's responsible), null = no restriction.</summary>
public sealed record ExpenseListFilter(
    ExpensePeriod Period,
    Guid? CategoryId,
    ExpensePaymentFilter Payment,
    ExpenseJobFilterKind JobKind,
    Guid? JobId,
    string? Search,
    Guid? OnlyResponsibleId);

/// <summary>One page of rows plus the category groups of the whole filtered set (the one grouped query behind the totals).</summary>
public sealed record ExpenseListPage(IReadOnlyList<ExpenseView> Items, IReadOnlyList<ExpenseCategoryGroup> Groups);

/// <summary>Expenses of the current organization only (tenant filter); the Sales scope is applied in one place for reads.</summary>
public interface IExpenseRepository
{
    /// <summary>The tracked expense, for a write (only Owner and Finance write: no Sales scope).</summary>
    Task<Expense?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<ExpenseView?> GetViewByIdAsync(Guid id, Guid? onlyResponsibleId, CancellationToken cancellationToken);

    Task<ExpenseListPage> GetListAsync(ExpenseListFilter filter, DateOnly today, int pageIndex, int pageSize, CancellationToken cancellationToken);

    /// <summary>The expense's version as the database has it now, read fresh; null when it is gone.</summary>
    Task<uint?> GetCurrentVersionAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(Expense expense, CancellationToken cancellationToken);

    void Remove(Expense expense);

    /// <summary>Makes the save conditional on the version the caller read (and writes the row even when no value changed).</summary>
    void ExpectVersion(Expense expense, uint version);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
