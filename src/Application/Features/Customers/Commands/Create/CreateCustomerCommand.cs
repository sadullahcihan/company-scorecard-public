using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Application.Features.Customers.Profiles;
using CompanyScorecard.Application.Features.Customers.Rules;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Customers.Commands.Create;

/// <summary>No organization id here: the customer belongs to the caller's organization (from the token).</summary>
public sealed record CreateCustomerCommand(string Title, string? Contact, string[]? Tags = null)
    : IRequest<CustomerResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.CustomerWriters;
}

public sealed class CreateCustomerCommandHandler(
    ICustomerRepository customerRepository,
    CustomerBusinessRules customerBusinessRules,
    CustomerMapper mapper) : IRequestHandler<CreateCustomerCommand, CustomerResponse>
{
    public async Task<CustomerResponse> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = mapper.ToEntity(request);
        customer.Title = customer.Title.Trim();
        customer.Tags = CustomerTags.Normalize(request.Tags);
        await customerBusinessRules.TitleShouldBeUniqueAsync(customer.Title, null, cancellationToken);
        await customerRepository.AddAsync(customer, cancellationToken);
        await customerRepository.SaveChangesAsync(cancellationToken);
        return mapper.ToResponse(customer);
    }
}

public sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(200);
        RuleFor(c => c.Contact).MaximumLength(200);
        RuleFor(c => c.Tags).MustBeValidTags();
    }
}
