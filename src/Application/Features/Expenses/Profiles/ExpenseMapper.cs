using CompanyScorecard.Application.Features.Expenses.Dtos;
using CompanyScorecard.Application.Services.Repositories;

namespace CompanyScorecard.Application.Features.Expenses.Profiles;

/// <summary>
/// Hand-written mapping to API responses (like <c>JobMapper</c>, not Mapperly: <c>IsOverdue</c> and <c>OverdueDays</c> come
/// from the pure rule in <see cref="ExpenseOverdue"/> over today in the organization's zone, and the wire names of the status
/// from <see cref="ExpenseWireNames"/>). A plan amendment records the choice (A-3).
/// </summary>
public sealed class ExpenseMapper
{
    public ExpenseItemResponse ToItem(ExpenseView view, DateOnly today)
    {
        var expense = view.Expense;
        return new ExpenseItemResponse(
            expense.Id,
            expense.ExpenseDate,
            expense.Amount,
            expense.CategoryId,
            view.CategoryName,
            expense.Supplier,
            expense.Note,
            view.Job is { } job ? new ExpenseJobResponse(job.Id, job.Number, job.Title) : null,
            ExpenseWireNames.ToWire(expense.PaymentStatus),
            expense.PaidOn,
            expense.DueOn,
            ExpenseOverdue.IsOverdue(expense.PaymentStatus, expense.DueOn, today),
            ExpenseOverdue.DaysPastDue(expense.PaymentStatus, expense.DueOn, today),
            expense.Version);
    }

    public ExpenseTotalsResponse ToTotals(ExpenseTotals totals) =>
        new(
            totals.Count,
            totals.Total,
            totals.Paid,
            totals.ToPay,
            totals.OverdueAmount,
            totals.OverdueCount,
            totals.ByCategory.Select(c => new ExpenseCategoryTotalResponse(c.CategoryId, c.Name, c.Count, c.Amount)).ToList());

    public ExpensePeriodResponse ToPeriod(ExpensePeriod period) => new(period.Key, period.Label, period.From, period.To);
}
