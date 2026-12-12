using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class ExpenseCategoryRepository(ScorecardDbContext context) : IExpenseCategoryRepository
{
    public async Task<IReadOnlyList<ExpenseCategoryRow>> GetListAsync(CancellationToken cancellationToken)
    {
        // The count is one correlated aggregate over the tenant-filtered expenses (T-3: nothing is counted client-side).
        var rows = await context.ExpenseCategories.AsNoTracking()
            .OrderBy(c => EF.Functions.Collate(c.Name, ScorecardDbContext.TurkishCollation))
            .ThenBy(c => c.Id)
            .Select(c => new { Category = c, Count = context.Expenses.Count(e => e.CategoryId == c.Id) })
            .ToListAsync(cancellationToken);
        return rows.Select(row => new ExpenseCategoryRow(row.Category, row.Count)).ToList();
    }

    public Task<ExpenseCategory?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.ExpenseCategories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        context.ExpenseCategories.AsNoTracking().AnyAsync(c => c.Id == id, cancellationToken);

    // CA1304/CA1311 do not apply: inside the query expression ToLower() is translated to PostgreSQL lower() and never runs in
    // .NET, so no .NET culture is involved; the case folding is the turkish_icu collation's (T-14).
#pragma warning disable CA1304, CA1311
    public Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken cancellationToken) =>
        // The same expression as the unique index ux_expense_categories_organization_id_name_tr, so the rule and the index agree.
        context.ExpenseCategories.AnyAsync(
            c => EF.Functions.Collate(c.Name, ScorecardDbContext.TurkishCollation).ToLower()
                    == EF.Functions.Collate(name, ScorecardDbContext.TurkishCollation).ToLower()
                && (excludeId == null || c.Id != excludeId),
            cancellationToken);
#pragma warning restore CA1304, CA1311

    public Task<bool> IsUsedAsync(Guid id, CancellationToken cancellationToken) =>
        context.Expenses.AnyAsync(e => e.CategoryId == id, cancellationToken);

    public async Task<uint?> GetCurrentVersionAsync(Guid id, CancellationToken cancellationToken) =>
        await context.ExpenseCategories.AsNoTracking().Where(c => c.Id == id).Select(c => (uint?)c.Version).SingleOrDefaultAsync(cancellationToken);

    public async Task AddAsync(ExpenseCategory category, CancellationToken cancellationToken) =>
        await context.ExpenseCategories.AddAsync(category, cancellationToken);

    public void Remove(ExpenseCategory category) => context.ExpenseCategories.Remove(category);

    public void ExpectVersion(ExpenseCategory category, uint version)
    {
        var entry = context.Entry(category);
        entry.Property(c => c.Version).OriginalValue = version;

        // Always write the row, so a stale version is detected even when no value changed (a deleted row is checked by its delete).
        if (entry.State != EntityState.Deleted)
        {
            entry.Property(c => c.UpdatedAt).IsModified = true;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
