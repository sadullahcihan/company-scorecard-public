using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Queries.GetByNumber;

/// <summary>A quote by its <c>TKF-YYYY-NNN</c> number; an unknown number or another organization's → 404.</summary>
public sealed record GetByNumberQuoteQuery(string Number) : IRequest<QuoteDetailResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetByNumberQuoteQueryHandler(QuoteReader reader) : IRequestHandler<GetByNumberQuoteQuery, QuoteDetailResponse>
{
    public Task<QuoteDetailResponse> Handle(GetByNumberQuoteQuery request, CancellationToken cancellationToken) =>
        reader.GetDetailByNumberAsync(request.Number, cancellationToken);
}

public sealed class GetByNumberQuoteQueryValidator : AbstractValidator<GetByNumberQuoteQuery>
{
    public GetByNumberQuoteQueryValidator()
    {
        RuleFor(q => q.Number).NotEmpty().MaximumLength(20);
    }
}
