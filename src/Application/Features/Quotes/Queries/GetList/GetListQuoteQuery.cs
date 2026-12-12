using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Quotes.Constants;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Queries.GetList;

/// <summary>
/// The pipeline (spec 0006 requirement 7). <c>Status</c> is open (default), closed or all; the page size
/// is fixed at 50, newest change first.
/// </summary>
public sealed record GetListQuoteQuery(string? Status, Guid? ResponsibleId, string? Search, int PageIndex = 0)
    : IRequest<QuoteListResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetListQuoteQueryHandler(QuoteReader reader) : IRequestHandler<GetListQuoteQuery, QuoteListResponse>
{
    public Task<QuoteListResponse> Handle(GetListQuoteQuery request, CancellationToken cancellationToken)
    {
        var status = request.Status switch
        {
            "closed" => QuoteStatusFilter.Closed,
            "all" => QuoteStatusFilter.All,
            _ => QuoteStatusFilter.Open,
        };
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        return reader.GetListAsync(new QuoteListFilter(status, request.ResponsibleId, search), request.PageIndex, cancellationToken);
    }
}

public sealed class GetListQuoteQueryValidator : AbstractValidator<GetListQuoteQuery>
{
    /// <summary>Keeps pageIndex * 50 far from int overflow.</summary>
    public const int MaxPageIndex = 100_000;

    public GetListQuoteQueryValidator()
    {
        RuleFor(q => q.Status).Must(status => status is null or "open" or "closed" or "all").WithMessage(QuotesMessages.StatusFilterInvalid);
        RuleFor(q => q.Search).MaximumLength(200).WithMessage(QuotesMessages.SearchTooLong);
        RuleFor(q => q.PageIndex).InclusiveBetween(0, MaxPageIndex).WithMessage(QuotesMessages.PageIndexInvalid);
    }
}
