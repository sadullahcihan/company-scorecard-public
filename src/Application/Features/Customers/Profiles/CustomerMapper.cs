using CompanyScorecard.Application.Features.Customers.Commands.Create;
using CompanyScorecard.Application.Features.Customers.Commands.Update;
using CompanyScorecard.Application.Features.Customers.Dtos;
using CompanyScorecard.Domain.Entities;
using Riok.Mapperly.Abstractions;

namespace CompanyScorecard.Application.Features.Customers.Profiles;

/// <summary>Compile-time mapping (Mapperly). Every ignored member is named here on purpose (T-7).</summary>
[Mapper]
public partial class CustomerMapper
{
    [MapperIgnoreSource(nameof(Customer.OrganizationId))]
    public partial CustomerResponse ToResponse(Customer customer);

    // OrganizationId is stamped by Persistence from the token, never taken from a request.
    [MapperIgnoreSource(nameof(CreateCustomerCommand.Roles))]
    [MapperIgnoreSource(nameof(CreateCustomerCommand.Tags))]
    [MapperIgnoreTarget(nameof(Customer.Id))]
    [MapperIgnoreTarget(nameof(Customer.OrganizationId))]
    [MapperIgnoreTarget(nameof(Customer.CreatedAt))]
    [MapperIgnoreTarget(nameof(Customer.UpdatedAt))]
    [MapperIgnoreTarget(nameof(Customer.Tags))]
    public partial Customer ToEntity(CreateCustomerCommand command);

    [MapperIgnoreSource(nameof(UpdateCustomerCommand.Id))]
    [MapperIgnoreSource(nameof(UpdateCustomerCommand.Roles))]
    [MapperIgnoreSource(nameof(UpdateCustomerCommand.Tags))]
    [MapperIgnoreTarget(nameof(Customer.Id))]
    [MapperIgnoreTarget(nameof(Customer.OrganizationId))]
    [MapperIgnoreTarget(nameof(Customer.CreatedAt))]
    [MapperIgnoreTarget(nameof(Customer.UpdatedAt))]
    [MapperIgnoreTarget(nameof(Customer.Tags))]
    public partial void Apply(UpdateCustomerCommand command, Customer customer);
}
