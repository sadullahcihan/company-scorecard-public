using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Expenses.Dtos;
using CompanyScorecard.Application.Features.Expenses.Rules;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Expenses.Commands.Update;

/// <summary>
/// Edits an expense in place (spec 0010; the expense is a record of fact, not revision-chained). Carries the version the caller
/// read: a stale one is a 409. Editing Ödendi back to Ödenecek clears the payment date and needs a due date.
/// </summary>
public sealed record UpdateExpenseCommand(Guid Id, ExpenseInput Input, uint? Version)
    : IRequest<ExpenseItemResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.ExpenseWriters;
}

public sealed class UpdateExpenseCommandHandler(
    IExpenseRepository expenseRepository,
    IExpenseCategoryRepository categoryRepository,
    IJobRepository jobRepository,
    IOrganizationCalendar calendar,
    JobAccessScope jobScope,
    ExpenseBusinessRules rules,
    ExpenseEventWriter eventWriter,
    ExpenseReader reader) : IRequestHandler<UpdateExpenseCommand, ExpenseItemResponse>
{
    public async Task<ExpenseItemResponse> Handle(UpdateExpenseCommand request, CancellationToken cancellationToken)
    {
        var expense = await expenseRepository.GetByIdAsync(request.Id, cancellationToken);
        rules.ExpenseShouldExist(expense);
        var version = request.Version!.Value;
        rules.ExpenseShouldBeAtVersion(expense, version);

        var input = request.Input;
        var today = await rules.RunFactRulesAsync(
            expenseRepository,
            expense.Id,
            version,
            async () =>
            {
                var date = await calendar.TodayAsync(cancellationToken);
                rules.InputShouldBeValid(input, date, await categoryRepository.ExistsAsync(input.CategoryId!.Value, cancellationToken));
                if (input.JobId is { } jobId)
                {
                    rules.JobShouldExist(await jobRepository.ExistsAsync(jobId, jobScope.OnlyResponsibleId, cancellationToken));
                }

                return date;
            },
            cancellationToken);

        var before = ExpenseSnapshot.Of(expense);
        ExpenseWireNames.TryParsePaymentStatus(input.PaymentStatus, out var status);
        var (paidOn, dueOn) = ExpenseDateRules.Normalize(status, input.PaidOn, input.DueOn);
        expense.ExpenseDate = input.ExpenseDate!.Value;
        expense.Amount = input.Amount!.Value;
        expense.CategoryId = input.CategoryId!.Value;
        expense.Supplier = ExpenseCommandRules.Clean(input.Supplier);
        expense.Note = ExpenseCommandRules.Clean(input.Note);
        expense.JobId = input.JobId;
        expense.PaymentStatus = status;
        expense.PaidOn = paidOn;
        expense.DueOn = dueOn;

        var after = ExpenseSnapshot.Of(expense);
        await eventWriter.WriteAsync(
            ExpenseEventWriter.ExpenseEntityType,
            expense.Id,
            ExpenseEventType.ExpenseUpdated,
            ExpenseEventDetails.Of(after),
            ExpensePayload.Build(before, after, PastPeriod.IsPastPeriodEdit(before.ExpenseDate, after.ExpenseDate, today)),
            cancellationToken);
        expenseRepository.ExpectVersion(expense, version);
        await expenseRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetItemAsync(expense.Id, cancellationToken);
    }
}

public sealed class UpdateExpenseCommandValidator : AbstractValidator<UpdateExpenseCommand>
{
    public UpdateExpenseCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Input).MustBeAValidExpense();
        RuleFor(c => c.Version).MustCarryAnExpenseVersion().OverridePropertyName("Version");
    }
}
