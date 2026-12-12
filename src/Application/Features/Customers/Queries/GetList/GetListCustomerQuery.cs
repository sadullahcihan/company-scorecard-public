using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Constants;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Application.Features.Customers.Profiles;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Responses;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Customers.Queries.GetList;

public sealed record GetListCustomerQuery(int PageIndex = 0, int PageSize = 20)
    : IRequest<GetListResponse<CustomerResponse>>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetListCustomerQueryHandler(ICustomerRepository customerRepository, CustomerMapper mapper)
    : IRequestHandler<GetListCustomerQuery, GetListResponse<CustomerResponse>>
{
    public async Task<GetListResponse<CustomerResponse>> Handle(GetListCustomerQuery request, CancellationToken cancellationToken)
    {
        var page = await customerRepository.GetListAsync(request.PageIndex, request.PageSize, cancellationToken);
        return new GetListResponse<CustomerResponse>
        {
            Items = page.Items.Select(mapper.ToResponse).ToList(),
            Index = page.Index,
            Size = page.Size,
            Count = page.Count,
            Pages = page.Pages,
            HasPrevious = page.HasPrevious,
            HasNext = page.HasNext,
        };
    }
}

public sealed class GetListCustomerQueryValidator : AbstractValidator<GetListCustomerQuery>
{
    /// <summary>Keeps pageIndex * pageSize far from int overflow (a negative OFFSET was a 500; review round 1, F-5).</summary>
    public const int MaxPageIndex = 100_000;

    public GetListCustomerQueryValidator()
    {
        RuleFor(q => q.PageIndex).GreaterThanOrEqualTo(0);
        RuleFor(q => q.PageIndex).LessThanOrEqualTo(MaxPageIndex).WithMessage(CustomersMessages.PageIndexTooLarge);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
    }
}
