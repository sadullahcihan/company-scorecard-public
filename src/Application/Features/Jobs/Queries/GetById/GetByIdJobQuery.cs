using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Queries.GetById;

public sealed record GetByIdJobQuery(Guid Id) : IRequest<JobDetailResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetByIdJobQueryHandler(JobReader reader) : IRequestHandler<GetByIdJobQuery, JobDetailResponse>
{
    public Task<JobDetailResponse> Handle(GetByIdJobQuery request, CancellationToken cancellationToken) =>
        reader.GetDetailAsync(request.Id, cancellationToken);
}

public sealed class GetByIdJobQueryValidator : AbstractValidator<GetByIdJobQuery>
{
    public GetByIdJobQueryValidator()
    {
        RuleFor(q => q.Id).NotEmpty();
    }
}
