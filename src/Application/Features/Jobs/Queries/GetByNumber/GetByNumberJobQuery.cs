using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Queries.GetByNumber;

public sealed record GetByNumberJobQuery(string Number) : IRequest<JobDetailResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetByNumberJobQueryHandler(JobReader reader) : IRequestHandler<GetByNumberJobQuery, JobDetailResponse>
{
    public Task<JobDetailResponse> Handle(GetByNumberJobQuery request, CancellationToken cancellationToken) =>
        reader.GetDetailByNumberAsync(request.Number.Trim().ToUpperInvariant(), cancellationToken);
}

public sealed class GetByNumberJobQueryValidator : AbstractValidator<GetByNumberJobQuery>
{
    public GetByNumberJobQueryValidator()
    {
        RuleFor(q => q.Number).NotEmpty().MaximumLength(20);
    }
}
