using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Expenses.Dtos;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Services.Repositories;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Expenses.Queries.GetJobs;

/// <summary>The job picker and filter of the expense page: <c>[{id, number, title}]</c> by number; Sales gets its own jobs only.</summary>
public sealed record GetJobsExpenseQuery : IRequest<IReadOnlyList<ExpenseJobOptionResponse>>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetJobsExpenseQueryHandler(IJobRepository jobRepository, JobAccessScope scope)
    : IRequestHandler<GetJobsExpenseQuery, IReadOnlyList<ExpenseJobOptionResponse>>
{
    public async Task<IReadOnlyList<ExpenseJobOptionResponse>> Handle(GetJobsExpenseQuery request, CancellationToken cancellationToken)
    {
        var options = await jobRepository.GetOptionsAsync(scope.OnlyResponsibleId, cancellationToken);
        return options.Select(o => new ExpenseJobOptionResponse(o.Id, o.Number, o.Title)).ToList();
    }
}
