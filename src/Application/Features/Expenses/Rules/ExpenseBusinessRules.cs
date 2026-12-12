using System.Diagnostics.CodeAnalysis;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Rules;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;

namespace CompanyScorecard.Application.Features.Expenses.Rules;

public class ExpenseBusinessRules : BaseBusinessRules
{
    /// <summary>
    /// The repository only sees the current organization (and, for Sales, the expenses of its jobs), so another organization's
    /// expense arrives here as null and gets the same 404 as an id that does not exist.
    /// </summary>
    public void ExpenseShouldExist<T>([NotNull] T? expense)
        where T : class
    {
        if (expense is null)
        {
            throw new NotFoundException(ExpensesMessages.ExpenseNotFound);
        }
    }

    /// <summary>
    /// The version the caller read is still the expense's. Checked first so a stale caller is told "changed in the meantime" (409)
    /// rather than a business message computed from data that has moved on; the conditional write at save time
    /// (<c>ExpectVersion</c>) is the backstop for a change that lands between this check and the save.
    /// </summary>
    public void ExpenseShouldBeAtVersion(Expense expense, uint version) => ExpenseShouldBeAtVersion(expense.Version, version);

    /// <summary>The same check against a version read fresh from the database; an expense that is gone (null) counts as moved on, so also a 409.</summary>
    public void ExpenseShouldBeAtVersion(uint? currentVersion, uint version)
    {
        if (currentVersion != version)
        {
            throw new ConcurrencyConflictException(ExpensesMessages.ConcurrencyConflict);
        }
    }

    /// <summary>
    /// Runs the reads and fact-based rules that follow the version check (T-16). If one fails with a business, not-found or
    /// validation error, the failure may have been computed from data a concurrent writer changed after the check: the expense's
    /// version is re-read (fresh) and, when it moved or the expense is gone, the caller gets the 409 instead; otherwise the
    /// original exception is rethrown unchanged. The extra query runs only on failure.
    /// </summary>
    public async Task<T> RunFactRulesAsync<T>(IExpenseRepository expenseRepository, Guid expenseId, uint version, Func<Task<T>> factRules, CancellationToken cancellationToken)
    {
        try
        {
            return await factRules();
        }
        catch (Exception error) when (error is BusinessException or NotFoundException or ValidationException)
        {
            ExpenseShouldBeAtVersion(await expenseRepository.GetCurrentVersionAsync(expenseId, cancellationToken), version);
            throw;
        }
    }

    /// <summary>A job of another organization (or, for Sales, a colleague's) does not exist for the caller: the same 404.</summary>
    public void JobShouldExist(bool exists)
    {
        if (!exists)
        {
            throw new NotFoundException(ExpensesMessages.JobNotFound);
        }
    }

    /// <summary>
    /// Requirements 1 and 3, the checks that need the clock or the database (the validator sees only the request): the date
    /// rules relative to today and the category being one of the organization's. Every failing field is reported at once.
    /// </summary>
    public void InputShouldBeValid(ExpenseInput input, DateOnly today, bool categoryExists)
    {
        var errors = ExpenseDateRules.Check(input, today)
            .Select(e => new ValidationExceptionModel { Property = e.Property, Errors = [e.Message] })
            .ToList();
        if (!categoryExists)
        {
            errors.Add(new ValidationExceptionModel { Property = "CategoryId", Errors = [ExpensesMessages.CategoryNotFound] });
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }

    /// <summary>"Ödendi işaretle": the payment date is required and not after today.</summary>
    public void PaidOnShouldBeValid(DateOnly paidOn, DateOnly today)
    {
        if (paidOn > today)
        {
            throw new ValidationException([new ValidationExceptionModel { Property = "PaidOn", Errors = [ExpensesMessages.PaidOnInFuture] }]);
        }
    }

    /// <summary>Only an Ödenecek expense can be marked paid.</summary>
    public void ExpenseShouldBeToPay(Expense expense)
    {
        if (expense.PaymentStatus != PaymentStatus.ToPay)
        {
            throw new BusinessException(ExpensesMessages.AlreadyPaid);
        }
    }
}
