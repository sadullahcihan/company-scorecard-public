using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Expenses.Dtos;
using CompanyScorecard.Application.Features.Expenses.Rules;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Expenses.Commands.Create;

/// <summary>Records an expense (spec 0010, requirements 1 to 3). Owner and Finance only; the organization is the caller's.</summary>
public sealed record CreateExpenseCommand(ExpenseInput Input) : IRequest<ExpenseItemResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.ExpenseWriters;
}

public sealed class CreateExpenseCommandHandler(
    IExpenseRepository expenseRepository,
    IExpenseCategoryRepository categoryRepository,
    IJobRepository jobRepository,
    IOrganizationCalendar calendar,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    JobAccessScope jobScope,
    ExpenseBusinessRules rules,
    ExpenseEventWriter eventWriter,
    ExpenseReader reader) : IRequestHandler<CreateExpenseCommand, ExpenseItemResponse>
{
    public async Task<ExpenseItemResponse> Handle(CreateExpenseCommand request, CancellationToken cancellationToken)
    {
        // The validator guarantees presence and shape; what needs today or the database is checked here.
        var input = request.Input;
        var today = await calendar.TodayAsync(cancellationToken);
        rules.InputShouldBeValid(input, today, await categoryRepository.ExistsAsync(input.CategoryId!.Value, cancellationToken));
        if (input.JobId is { } jobId)
        {
            rules.JobShouldExist(await jobRepository.ExistsAsync(jobId, jobScope.OnlyResponsibleId, cancellationToken));
        }

        ExpenseWireNames.TryParsePaymentStatus(input.PaymentStatus, out var status);
        var (paidOn, dueOn) = ExpenseDateRules.Normalize(status, input.PaidOn, input.DueOn);
        var expense = new Expense
        {
            Id = Guid.CreateVersion7(timeProvider.GetUtcNow()),
            ExpenseDate = input.ExpenseDate!.Value,
            Amount = input.Amount!.Value,
            CategoryId = input.CategoryId.Value,
            Supplier = ExpenseCommandRules.Clean(input.Supplier),
            Note = ExpenseCommandRules.Clean(input.Note),
            JobId = input.JobId,
            PaymentStatus = status,
            PaidOn = paidOn,
            DueOn = dueOn,
            CreatedByUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
        };

        var snapshot = ExpenseSnapshot.Of(expense);
        await expenseRepository.AddAsync(expense, cancellationToken);
        await eventWriter.WriteAsync(
            ExpenseEventWriter.ExpenseEntityType,
            expense.Id,
            ExpenseEventType.ExpenseCreated,
            ExpenseEventDetails.Of(snapshot),
            ExpensePayload.Build(null, snapshot, PastPeriod.IsPastPeriodEdit(null, snapshot.ExpenseDate, today)),
            cancellationToken);
        await expenseRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetItemAsync(expense.Id, cancellationToken);
    }
}

public sealed class CreateExpenseCommandValidator : AbstractValidator<CreateExpenseCommand>
{
    public CreateExpenseCommandValidator()
    {
        RuleFor(c => c.Input).MustBeAValidExpense();
    }
}
