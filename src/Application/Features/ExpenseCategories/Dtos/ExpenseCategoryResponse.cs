namespace CompanyScorecard.Application.Features.ExpenseCategories.Dtos;

/// <summary><c>ExpenseCount</c> is null for Sales: the number of expenses of a category would reveal overhead it cannot see.</summary>
public sealed record ExpenseCategoryResponse(Guid Id, string Name, int? ExpenseCount, uint Version);
