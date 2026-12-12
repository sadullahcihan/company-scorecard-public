using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Jobs.Queries.GetList;

/// <summary>
/// İşler ve Gelir (spec 0009 requirement 11). <c>Status</c> is open (default), closed or all; <c>Collection</c> is all (default) or
/// overdue; the page size is fixed at 50, last changed first. Sales sees only its own jobs (<see cref="JobAccessScope"/>).
/// </summary>
public sealed record GetListJobQuery(string? Status, Guid? ResponsibleId, string? Collection, string? Search, int PageIndex = 0)
    : IRequest<JobListResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetListJobQueryHandler(JobReader reader) : IRequestHandler<GetListJobQuery, JobListResponse>
{
    public Task<JobListResponse> Handle(GetListJobQuery request, CancellationToken cancellationToken)
    {
        var status = request.Status switch
        {
            "closed" => JobStatusFilter.Closed,
            "all" => JobStatusFilter.All,
            _ => JobStatusFilter.Open,
        };
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var filter = new JobListFilter(status, request.ResponsibleId, request.Collection == "overdue", search, null);
        return reader.GetListAsync(filter, request.PageIndex, cancellationToken);
    }
}

public sealed class GetListJobQueryValidator : AbstractValidator<GetListJobQuery>
{
    /// <summary>Keeps pageIndex * 50 far from int overflow.</summary>
    public const int MaxPageIndex = 100_000;

    public GetListJobQueryValidator()
    {
        RuleFor(q => q.Status).Must(status => status is null or "open" or "closed" or "all").WithMessage(JobsMessages.StatusFilterInvalid);
        RuleFor(q => q.Collection).Must(collection => collection is null or "all" or "overdue").WithMessage(JobsMessages.CollectionFilterInvalid);
        RuleFor(q => q.Search).MaximumLength(200).WithMessage(JobsMessages.SearchTooLong);
        RuleFor(q => q.PageIndex).InclusiveBetween(0, MaxPageIndex).WithMessage(JobsMessages.PageIndexInvalid);
    }
}
