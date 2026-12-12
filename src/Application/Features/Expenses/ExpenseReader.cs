using CompanyScorecard.Application.Features.Expenses.Dtos;
using CompanyScorecard.Application.Features.Expenses.Profiles;
using CompanyScorecard.Application.Features.Expenses.Rules;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>
/// Builds expense responses from the repository and the organization's calendar. Used by the queries and by every command, so a
/// write answers with the same item a read shows. Every read carries the Sales scope (<see cref="JobAccessScope"/>).
/// </summary>
public sealed class ExpenseReader(
    IExpenseRepository expenseRepository,
    IOrganizationCalendar calendar,
    JobAccessScope scope,
    ExpenseMapper mapper,
    ExpenseBusinessRules rules)
{
    public const int PageSize = 50;

    public async Task<ExpenseItemResponse> GetItemAsync(Guid id, CancellationToken cancellationToken)
    {
        var view = await expenseRepository.GetViewByIdAsync(id, scope.OnlyResponsibleId, cancellationToken);
        rules.ExpenseShouldExist(view);
        return mapper.ToItem(view, await calendar.TodayAsync(cancellationToken));
    }

    public async Task<ExpenseListResponse> GetListAsync(ExpenseListFilter filter, int pageIndex, CancellationToken cancellationToken)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        var scoped = filter with { OnlyResponsibleId = scope.OnlyResponsibleId };
        var page = await expenseRepository.GetListAsync(scoped, today, pageIndex, PageSize, cancellationToken);

        // One grouped query, one snapshot of the data: the headline figures and the count are the sums of its rows.
        var totals = ExpenseTotals.Combine(page.Groups);
        var pages = (int)Math.Ceiling(totals.Count / (double)PageSize);
        return new ExpenseListResponse(
            mapper.ToPeriod(filter.Period),
            page.Items.Select(view => mapper.ToItem(view, today)).ToList(),
            totals.Count,
            pageIndex,
            PageSize,
            pages,
            pageIndex > 0,
            pageIndex + 1 < pages,
            mapper.ToTotals(totals));
    }
}
