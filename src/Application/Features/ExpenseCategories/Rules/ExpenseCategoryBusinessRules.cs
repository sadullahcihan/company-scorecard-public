using System.Diagnostics.CodeAnalysis;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.ExpenseCategories.Constants;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using NArchitecture.Core.Application.Rules;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;

namespace CompanyScorecard.Application.Features.ExpenseCategories.Rules;

public class ExpenseCategoryBusinessRules(IExpenseCategoryRepository categoryRepository) : BaseBusinessRules
{
    /// <summary>Another organization's category arrives as null and gets the same 404 as an id that does not exist.</summary>
    public void CategoryShouldExist<T>([NotNull] T? category)
        where T : class
    {
        if (category is null)
        {
            throw new NotFoundException(ExpenseCategoriesMessages.CategoryNotFound);
        }
    }

    /// <summary>The version the caller read is still the category's: checked first so a stale caller gets the 409, not a business message (T-16).</summary>
    public void CategoryShouldBeAtVersion(uint? currentVersion, uint version)
    {
        if (currentVersion != version)
        {
            throw new ConcurrencyConflictException(ExpenseCategoriesMessages.ConcurrencyConflict);
        }
    }

    /// <summary>
    /// Runs the reads and rules that follow the version check (T-16): a business, not-found or validation failure is re-checked
    /// against the category's version read fresh, and a moved or vanished category answers 409 instead.
    /// </summary>
    public async Task<T> RunFactRulesAsync<T>(Guid categoryId, uint version, Func<Task<T>> factRules, CancellationToken cancellationToken)
    {
        try
        {
            return await factRules();
        }
        catch (Exception error) when (error is BusinessException or NotFoundException or ValidationException)
        {
            CategoryShouldBeAtVersion(await categoryRepository.GetCurrentVersionAsync(categoryId, cancellationToken), version);
            throw;
        }
    }

    /// <summary>The name is unused in the organization, ignoring Turkish letter case; reported on the <c>Name</c> field.</summary>
    public async Task NameShouldBeUniqueAsync(string name, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await categoryRepository.NameExistsAsync(name, excludeId, cancellationToken))
        {
            throw new ValidationException([new ValidationExceptionModel { Property = "Name", Errors = [ExpenseCategoriesMessages.NameAlreadyExists] }]);
        }
    }

    /// <summary>A category used by at least one expense cannot be deleted (the foreign key catches a race with a concurrent create).</summary>
    public async Task CategoryShouldBeUnusedAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        if (await categoryRepository.IsUsedAsync(categoryId, cancellationToken))
        {
            throw new BusinessException(ExpenseCategoriesMessages.CategoryInUse);
        }
    }
}
