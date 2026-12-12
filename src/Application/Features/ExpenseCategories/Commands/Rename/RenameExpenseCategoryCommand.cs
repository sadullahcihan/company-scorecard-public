using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.ExpenseCategories.Dtos;
using CompanyScorecard.Application.Features.ExpenseCategories.Rules;
using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.ExpenseCategories.Commands.Rename;

/// <summary>Renames a category; it shows under the new name on every expense. Carries the version the caller read (stale → 409).</summary>
public sealed record RenameExpenseCategoryCommand(Guid Id, string? Name, uint? Version)
    : IRequest<ExpenseCategoryResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.ExpenseWriters;
}

public sealed class RenameExpenseCategoryCommandHandler(
    IExpenseCategoryRepository categoryRepository,
    ExpenseCategoryBusinessRules rules,
    ExpenseEventWriter eventWriter,
    ExpenseCategoryReader reader) : IRequestHandler<RenameExpenseCategoryCommand, ExpenseCategoryResponse>
{
    public async Task<ExpenseCategoryResponse> Handle(RenameExpenseCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await categoryRepository.GetByIdAsync(request.Id, cancellationToken);
        rules.CategoryShouldExist(category);
        var version = request.Version!.Value;
        rules.CategoryShouldBeAtVersion(category.Version, version);

        var name = request.Name!.Trim();
        await rules.RunFactRulesAsync(
            category.Id,
            version,
            async () =>
            {
                await rules.NameShouldBeUniqueAsync(name, category.Id, cancellationToken);
                return 0;
            },
            cancellationToken);

        var oldName = category.Name;
        category.Name = name;
        await eventWriter.WriteAsync(
            ExpenseEventWriter.CategoryEntityType,
            category.Id,
            ExpenseEventType.CategoryRenamed,
            $"from={oldName}; to={name}",
            CategoryPayload.Build(oldName, name),
            cancellationToken);
        categoryRepository.ExpectVersion(category, version);
        await categoryRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetAsync(category.Id, cancellationToken);
    }
}

public sealed class RenameExpenseCategoryCommandValidator : AbstractValidator<RenameExpenseCategoryCommand>
{
    public RenameExpenseCategoryCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).MustBeACategoryName().OverridePropertyName("Name");
        RuleFor(c => c.Version).MustCarryACategoryVersion().OverridePropertyName("Version");
    }
}
