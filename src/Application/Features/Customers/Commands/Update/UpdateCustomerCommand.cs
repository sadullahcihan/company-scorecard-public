using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Application.Features.Customers.Profiles;
using CompanyScorecard.Application.Features.Customers.Rules;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Customers.Commands.Update;

public sealed record UpdateCustomerCommand(Guid Id, string Title, string? Contact, string[]? Tags = null)
    : IRequest<CustomerResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.CustomerWriters;
}

public sealed class UpdateCustomerCommandHandler(
    ICustomerRepository customerRepository,
    CustomerBusinessRules customerBusinessRules,
    CustomerMapper mapper) : IRequestHandler<UpdateCustomerCommand, CustomerResponse>
{
    public async Task<CustomerResponse> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(request.Id, cancellationToken);
        customerBusinessRules.CustomerShouldExist(customer);

        mapper.Apply(request, customer);
        customer.Title = customer.Title.Trim();
        customer.Tags = CustomerTags.Normalize(request.Tags);
        await customerBusinessRules.TitleShouldBeUniqueAsync(customer.Title, customer.Id, cancellationToken);
        await customerRepository.SaveChangesAsync(cancellationToken);
        return mapper.ToResponse(customer);
    }
}

public sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Title).NotEmpty().MaximumLength(200);
        RuleFor(c => c.Contact).MaximumLength(200);
        RuleFor(c => c.Tags).MustBeValidTags();
    }
}
