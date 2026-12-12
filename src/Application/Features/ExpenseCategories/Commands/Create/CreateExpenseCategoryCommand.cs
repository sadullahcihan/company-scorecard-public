using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.ExpenseCategories.Dtos;
using CompanyScorecard.Application.Features.ExpenseCategories.Rules;
using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.ExpenseCategories.Commands.Create;

/// <summary>Adds a category (spec 0010 requirement 7). Owner and Finance only.</summary>
public sealed record CreateExpenseCategoryCommand(string? Name) : IRequest<ExpenseCategoryResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.ExpenseWriters;
}

public sealed class CreateExpenseCategoryCommandHandler(
    IExpenseCategoryRepository categoryRepository,
    TimeProvider timeProvider,
    ExpenseCategoryBusinessRules rules,
    ExpenseEventWriter eventWriter,
    ExpenseCategoryReader reader) : IRequestHandler<CreateExpenseCategoryCommand, ExpenseCategoryResponse>
{
    public async Task<ExpenseCategoryResponse> Handle(CreateExpenseCategoryCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name!.Trim();
        await rules.NameShouldBeUniqueAsync(name, null, cancellationToken);

        var category = new ExpenseCategory { Id = Guid.CreateVersion7(timeProvider.GetUtcNow()), Name = name };
        await categoryRepository.AddAsync(category, cancellationToken);
        await eventWriter.WriteAsync(
            ExpenseEventWriter.CategoryEntityType,
            category.Id,
            ExpenseEventType.CategoryAdded,
            $"name={name}",
            CategoryPayload.Build(null, name),
            cancellationToken);
        await categoryRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetAsync(category.Id, cancellationToken);
    }
}

public sealed class CreateExpenseCategoryCommandValidator : AbstractValidator<CreateExpenseCategoryCommand>
{
    public CreateExpenseCategoryCommandValidator()
    {
        RuleFor(c => c.Name).MustBeACategoryName().OverridePropertyName("Name");
    }
}
