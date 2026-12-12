using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Rules;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Customers.Commands.Delete;

public sealed record DeleteCustomerCommand(Guid Id) : IRequest, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.CustomerWriters;
}

public sealed class DeleteCustomerCommandHandler(
    ICustomerRepository customerRepository,
    CustomerBusinessRules customerBusinessRules) : IRequestHandler<DeleteCustomerCommand>
{
    public async Task Handle(DeleteCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(request.Id, cancellationToken);
        customerBusinessRules.CustomerShouldExist(customer);
        await customerBusinessRules.CustomerShouldHaveNoQuotesAsync(customer.Id, cancellationToken);

        customerRepository.Remove(customer);
        await customerRepository.SaveChangesAsync(cancellationToken);
    }
}

public sealed class DeleteCustomerCommandValidator : AbstractValidator<DeleteCustomerCommand>
{
    public DeleteCustomerCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
    }
}
