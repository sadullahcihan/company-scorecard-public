using System.Diagnostics.CodeAnalysis;
using CompanyScorecard.Application.Features.Customers.Constants;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using NArchitecture.Core.Application.Rules;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;

namespace CompanyScorecard.Application.Features.Customers.Rules;

public class CustomerBusinessRules(ICustomerRepository customerRepository) : BaseBusinessRules
{
    /// <summary>
    /// The repository only sees the current organization, so a customer of another organization
    /// arrives here as null and gets the same 404 as an id that does not exist.
    /// </summary>
    public void CustomerShouldExist([NotNull] Customer? customer)
    {
        if (customer is null)
        {
            throw new NotFoundException(CustomersMessages.CustomerNotFound);
        }
    }

    /// <summary>AC-3: a second customer whose title differs only in letter case (Turkish rules) is refused.</summary>
    public async Task TitleShouldBeUniqueAsync(string title, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await customerRepository.TitleExistsAsync(title, excludeId, cancellationToken))
        {
            throw new BusinessException(CustomersMessages.TitleAlreadyExists);
        }
    }

    /// <summary>AC-3: a customer that has quotes cannot be deleted.</summary>
    public async Task CustomerShouldHaveNoQuotesAsync(Guid customerId, CancellationToken cancellationToken)
    {
        if (await customerRepository.HasQuotesAsync(customerId, cancellationToken))
        {
            throw new BusinessException(CustomersMessages.CustomerHasQuotes);
        }
    }
}
