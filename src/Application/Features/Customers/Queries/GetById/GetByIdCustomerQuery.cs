using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Application.Features.Customers.Profiles;
using CompanyScorecard.Application.Features.Customers.Rules;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Customers.Queries.GetById;

public sealed record GetByIdCustomerQuery(Guid Id) : IRequest<CustomerResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetByIdCustomerQueryHandler(
    ICustomerRepository customerRepository,
    CustomerBusinessRules customerBusinessRules,
    CustomerMapper mapper) : IRequestHandler<GetByIdCustomerQuery, CustomerResponse>
{
    public async Task<CustomerResponse> Handle(GetByIdCustomerQuery request, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(request.Id, cancellationToken);
        customerBusinessRules.CustomerShouldExist(customer);
        return mapper.ToResponse(customer);
    }
}

public sealed class GetByIdCustomerQueryValidator : AbstractValidator<GetByIdCustomerQuery>
{
    public GetByIdCustomerQueryValidator()
    {
        RuleFor(q => q.Id).NotEmpty();
    }
}
