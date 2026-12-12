using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.ExpenseCategories.Rules;
using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.ExpenseCategories.Commands.Delete;

/// <summary>
/// Deletes a category that no expense uses (spec 0010 requirement 7) — refused with a message when one does, however the request
/// arrives (the foreign key catches a race). Carries the version the caller read (stale → 409).
/// </summary>
public sealed record DeleteExpenseCategoryCommand(Guid Id, uint? Version) : IRequest, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.ExpenseWriters;
}

public sealed class DeleteExpenseCategoryCommandHandler(
    IExpenseCategoryRepository categoryRepository,
    ExpenseCategoryBusinessRules rules,
    ExpenseEventWriter eventWriter) : IRequestHandler<DeleteExpenseCategoryCommand>
{
    public async Task Handle(DeleteExpenseCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await categoryRepository.GetByIdAsync(request.Id, cancellationToken);
        rules.CategoryShouldExist(category);
        var version = request.Version!.Value;
        rules.CategoryShouldBeAtVersion(category.Version, version);

        await rules.RunFactRulesAsync(
            category.Id,
            version,
            async () =>
            {
                await rules.CategoryShouldBeUnusedAsync(category.Id, cancellationToken);
                return 0;
            },
            cancellationToken);

        await eventWriter.WriteAsync(
            ExpenseEventWriter.CategoryEntityType,
            category.Id,
            ExpenseEventType.CategoryDeleted,
            $"name={category.Name}",
            CategoryPayload.Build(category.Name, null),
            cancellationToken);
        categoryRepository.Remove(category);
        categoryRepository.ExpectVersion(category, version);
        await categoryRepository.SaveChangesAsync(cancellationToken);
    }
}

public sealed class DeleteExpenseCategoryCommandValidator : AbstractValidator<DeleteExpenseCategoryCommand>
{
    public DeleteExpenseCategoryCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Version).MustCarryACategoryVersion().OverridePropertyName("Version");
    }
}
