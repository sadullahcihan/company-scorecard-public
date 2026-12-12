using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

public class ExpenseRepository(ScorecardDbContext context) : IExpenseRepository
{
    public Task<Expense?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Expenses.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<ExpenseView?> GetViewByIdAsync(Guid id, Guid? onlyResponsibleId, CancellationToken cancellationToken)
    {
        var row = await ApplyScope(Joined(), onlyResponsibleId).Where(r => r.Expense.Id == id).SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : ToView(row);
    }

    public async Task<uint?> GetCurrentVersionAsync(Guid id, CancellationToken cancellationToken) =>
        await context.Expenses.AsNoTracking().Where(e => e.Id == id).Select(e => (uint?)e.Version).SingleOrDefaultAsync(cancellationToken);

    // CA1304/CA1311 do not apply: inside the query expressions ToLower() is translated to PostgreSQL lower() and never runs in
    // .NET, so no .NET culture is involved; the case folding is the turkish_icu collation's (T-14).
#pragma warning disable CA1304, CA1311
    public async Task<ExpenseListPage> GetListAsync(ExpenseListFilter filter, DateOnly today, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        var rows = ApplyScope(Joined(), filter.OnlyResponsibleId);

        if (filter.Period.From is { } from)
        {
            rows = rows.Where(r => r.Expense.ExpenseDate >= from);
        }

        if (filter.Period.To is { } to)
        {
            rows = rows.Where(r => r.Expense.ExpenseDate <= to);
        }

        if (filter.CategoryId is { } categoryId)
        {
            rows = rows.Where(r => r.Expense.CategoryId == categoryId);
        }

        rows = filter.Payment switch
        {
            ExpensePaymentFilter.Paid => rows.Where(r => r.Expense.PaymentStatus == PaymentStatus.Paid),
            ExpensePaymentFilter.ToPay => rows.Where(r => r.Expense.PaymentStatus == PaymentStatus.ToPay),
            ExpensePaymentFilter.Overdue => rows.Where(r => r.Expense.PaymentStatus == PaymentStatus.ToPay && r.Expense.DueOn < today),
            _ => rows,
        };

        rows = filter.JobKind switch
        {
            ExpenseJobFilterKind.General => rows.Where(r => r.Expense.JobId == null),
            ExpenseJobFilterKind.One => rows.Where(r => r.Expense.JobId == filter.JobId),
            _ => rows,
        };

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // Turkish case-insensitive search over note, supplier and category name: lower(x COLLATE turkish_icu) on both
            // sides folds İ/i and I/ı (T-14). A null note or supplier makes its comparison null, which is not a match.
            var search = filter.Search;
            rows = rows.Where(r =>
                EF.Functions.Collate(r.Expense.Note!, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower())
                || EF.Functions.Collate(r.Expense.Supplier!, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower())
                || EF.Functions.Collate(r.CategoryName, ScorecardDbContext.TurkishCollation).ToLower()
                    .Contains(EF.Functions.Collate(search, ScorecardDbContext.TurkishCollation).ToLower()));
        }

        // The totals: ONE grouped SQL query over the whole filtered set (T-3, plan 0010 Risks: Money). Every sum is a decimal
        // sum in SQL; the handler adds the group rows, so paid + to-pay = total and the category sums = total by construction.
        var groupRows = await rows
            .GroupBy(r => new { r.Expense.CategoryId, r.CategoryName })
            .Select(g => new
            {
                g.Key.CategoryId,
                Name = g.Key.CategoryName,
                Count = g.Count(),
                Amount = g.Sum(r => r.Expense.Amount),
                Paid = g.Sum(r => r.Expense.PaymentStatus == PaymentStatus.Paid ? r.Expense.Amount : 0m),
                ToPay = g.Sum(r => r.Expense.PaymentStatus == PaymentStatus.ToPay ? r.Expense.Amount : 0m),
                OverdueAmount = g.Sum(r => r.Expense.PaymentStatus == PaymentStatus.ToPay && r.Expense.DueOn < today ? r.Expense.Amount : 0m),
                OverdueCount = g.Count(r => r.Expense.PaymentStatus == PaymentStatus.ToPay && r.Expense.DueOn < today),
            })
            .OrderByDescending(g => g.Amount)
            .ThenBy(g => g.Name)
            .ToListAsync(cancellationToken);
        var groups = groupRows
            .Select(g => new ExpenseCategoryGroup(g.CategoryId, g.Name, g.Count, g.Amount, g.Paid, g.ToPay, g.OverdueAmount, g.OverdueCount))
            .ToList();

        var page = await rows
            .OrderByDescending(r => r.Expense.ExpenseDate)
            .ThenByDescending(r => r.Expense.CreatedAt)
            .ThenByDescending(r => r.Expense.Id)
            .Skip(pageIndex * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new ExpenseListPage(page.Select(ToView).ToList(), groups);
    }
#pragma warning restore CA1304, CA1311

    public async Task AddAsync(Expense expense, CancellationToken cancellationToken) =>
        await context.Expenses.AddAsync(expense, cancellationToken);

    public void Remove(Expense expense) => context.Expenses.Remove(expense);

    public void ExpectVersion(Expense expense, uint version)
    {
        var entry = context.Entry(expense);
        entry.Property(e => e.Version).OriginalValue = version;

        // Always write the row, so a stale version is detected even when no value changed (a deleted row is checked by its delete).
        if (entry.State != EntityState.Deleted)
        {
            entry.Property(e => e.UpdatedAt).IsModified = true;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    /// <summary>Expense, category name and job (all through the tenant filter), one row per expense.</summary>
    private IQueryable<JoinedRow> Joined() =>
        from expense in context.Expenses.AsNoTracking()
        join category in context.ExpenseCategories on expense.CategoryId equals category.Id
        join job in context.Jobs on expense.JobId equals (Guid?)job.Id into jobs
        from job in jobs.DefaultIfEmpty()
        select new JoinedRow
        {
            Expense = expense,
            CategoryName = category.Name,
            JobId = job == null ? null : (Guid?)job.Id,
            JobNumber = job == null ? null : job.Number,
            JobTitle = job == null ? null : job.Title,
            JobResponsibleId = job == null ? null : (Guid?)job.ResponsibleUserId,
        };

    /// <summary>
    /// THE Sales scope (spec 0010 requirement 11), used by the page, the totals and by-id alike so the invariants cannot diverge:
    /// Sales sees only expenses whose job's responsible is the caller; general expenses and colleagues' jobs do not exist for it.
    /// </summary>
    private static IQueryable<JoinedRow> ApplyScope(IQueryable<JoinedRow> rows, Guid? onlyResponsibleId) =>
        onlyResponsibleId is { } responsibleId
            ? rows.Where(r => r.JobId != null && r.JobResponsibleId == responsibleId)
            : rows;

    private static ExpenseView ToView(JoinedRow row) =>
        new(row.Expense, row.CategoryName, row.JobId is { } jobId ? new ExpenseJobRef(jobId, row.JobNumber!, row.JobTitle!) : null);

    private sealed class JoinedRow
    {
        public required Expense Expense { get; init; }

        public required string CategoryName { get; init; }

        public Guid? JobId { get; init; }

        public string? JobNumber { get; init; }

        public string? JobTitle { get; init; }

        public Guid? JobResponsibleId { get; init; }
    }
}
