using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Queries.GetById;

public sealed record GetByIdQuoteQuery(Guid Id) : IRequest<QuoteDetailResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetByIdQuoteQueryHandler(QuoteReader reader) : IRequestHandler<GetByIdQuoteQuery, QuoteDetailResponse>
{
    public Task<QuoteDetailResponse> Handle(GetByIdQuoteQuery request, CancellationToken cancellationToken) =>
        reader.GetDetailAsync(request.Id, cancellationToken);
}

public sealed class GetByIdQuoteQueryValidator : AbstractValidator<GetByIdQuoteQuery>
{
    public GetByIdQuoteQueryValidator()
    {
        RuleFor(q => q.Id).NotEmpty();
    }
}
