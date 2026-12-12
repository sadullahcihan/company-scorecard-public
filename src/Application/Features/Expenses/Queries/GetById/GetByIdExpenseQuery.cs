using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Expenses.Dtos;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Expenses.Queries.GetById;

/// <summary>One expense; another organization's, or for Sales one outside its jobs, is a 404.</summary>
public sealed record GetByIdExpenseQuery(Guid Id) : IRequest<ExpenseItemResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetByIdExpenseQueryHandler(ExpenseReader reader) : IRequestHandler<GetByIdExpenseQuery, ExpenseItemResponse>
{
    public Task<ExpenseItemResponse> Handle(GetByIdExpenseQuery request, CancellationToken cancellationToken) =>
        reader.GetItemAsync(request.Id, cancellationToken);
}

public sealed class GetByIdExpenseQueryValidator : AbstractValidator<GetByIdExpenseQuery>
{
    public GetByIdExpenseQueryValidator()
    {
        RuleFor(q => q.Id).NotEmpty();
    }
}
