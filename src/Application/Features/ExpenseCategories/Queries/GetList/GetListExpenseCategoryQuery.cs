using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.ExpenseCategories.Dtos;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.ExpenseCategories.Queries.GetList;

/// <summary>Every category by name; all four roles read it (Sales needs the names for its filter, but not the counts).</summary>
public sealed record GetListExpenseCategoryQuery : IRequest<IReadOnlyList<ExpenseCategoryResponse>>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetListExpenseCategoryQueryHandler(ExpenseCategoryReader reader)
    : IRequestHandler<GetListExpenseCategoryQuery, IReadOnlyList<ExpenseCategoryResponse>>
{
    public Task<IReadOnlyList<ExpenseCategoryResponse>> Handle(GetListExpenseCategoryQuery request, CancellationToken cancellationToken) =>
        reader.GetListAsync(cancellationToken);
}
