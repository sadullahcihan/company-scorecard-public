using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Queries.GetNextNumber;

/// <summary>
/// The job number the next won quote would get — an advisory preview for the won confirmation, nothing is reserved. Asked by
/// the people who close quotes (Owner, Sales); the number is the organization's own and shows nothing of any job.
/// </summary>
public sealed record GetNextNumberJobQuery : IRequest<NextJobNumberResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.QuoteWriters;
}

public sealed class GetNextNumberJobQueryHandler(IJobNumberAllocator allocator) : IRequestHandler<GetNextNumberJobQuery, NextJobNumberResponse>
{
    public async Task<NextJobNumberResponse> Handle(GetNextNumberJobQuery request, CancellationToken cancellationToken) =>
        new(Job.FormatNumber(await allocator.PeekNextAsync(cancellationToken)));
}
