using CompanyScorecard.Application.Features.ExpenseCategories.Dtos;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.ExpenseCategories;

/// <summary>Builds category responses; the expense count is hidden from Sales.</summary>
public sealed class ExpenseCategoryReader(IExpenseCategoryRepository categoryRepository, ICurrentUser currentUser)
{
    public async Task<IReadOnlyList<ExpenseCategoryResponse>> GetListAsync(CancellationToken cancellationToken)
    {
        var showCount = currentUser.Role != Role.Sales;
        var rows = await categoryRepository.GetListAsync(cancellationToken);
        return rows.Select(row => new ExpenseCategoryResponse(row.Category.Id, row.Category.Name, showCount ? row.ExpenseCount : null, row.Category.Version)).ToList();
    }

    /// <summary>The category as a write answers it (writers are never Sales: the count is shown).</summary>
    public async Task<ExpenseCategoryResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        (await GetListAsync(cancellationToken)).Single(c => c.Id == id);
}
