using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Application.Features.Expenses.Dtos;
using CompanyScorecard.Application.Features.Expenses.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Expenses.Commands.MarkPaid;

/// <summary>"Ödendi işaretle": turns an Ödenecek (or overdue) expense into Ödendi with the payment date, one step from the list.</summary>
public sealed record MarkPaidExpenseCommand(Guid Id, DateOnly? PaidOn, uint? Version)
    : IRequest<ExpenseItemResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.ExpenseWriters;
}

public sealed class MarkPaidExpenseCommandHandler(
    IExpenseRepository expenseRepository,
    IOrganizationCalendar calendar,
    ExpenseBusinessRules rules,
    ExpenseEventWriter eventWriter,
    ExpenseReader reader) : IRequestHandler<MarkPaidExpenseCommand, ExpenseItemResponse>
{
    public async Task<ExpenseItemResponse> Handle(MarkPaidExpenseCommand request, CancellationToken cancellationToken)
    {
        var expense = await expenseRepository.GetByIdAsync(request.Id, cancellationToken);
        rules.ExpenseShouldExist(expense);
        var version = request.Version!.Value;
        rules.ExpenseShouldBeAtVersion(expense, version);

        var paidOn = request.PaidOn!.Value;
        var today = await rules.RunFactRulesAsync(
            expenseRepository,
            expense.Id,
            version,
            async () =>
            {
                var date = await calendar.TodayAsync(cancellationToken);
                rules.ExpenseShouldBeToPay(expense);
                rules.PaidOnShouldBeValid(paidOn, date);
                return date;
            },
            cancellationToken);

        var before = ExpenseSnapshot.Of(expense);
        expense.PaymentStatus = PaymentStatus.Paid;
        expense.PaidOn = paidOn;
        expense.DueOn = null;

        var after = ExpenseSnapshot.Of(expense);
        await eventWriter.WriteAsync(
            ExpenseEventWriter.ExpenseEntityType,
            expense.Id,
            ExpenseEventType.ExpensePaid,
            ExpenseEventDetails.Of(after),
            ExpensePayload.Build(before, after, PastPeriod.IsPastPeriodEdit(before.ExpenseDate, after.ExpenseDate, today)),
            cancellationToken);
        expenseRepository.ExpectVersion(expense, version);
        await expenseRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetItemAsync(expense.Id, cancellationToken);
    }
}

public sealed class MarkPaidExpenseCommandValidator : AbstractValidator<MarkPaidExpenseCommand>
{
    public MarkPaidExpenseCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.PaidOn).Must(date => date is not null).WithMessage(ExpensesMessages.PaidOnRequired).OverridePropertyName("PaidOn");
        RuleFor(c => c.Version).MustCarryAnExpenseVersion().OverridePropertyName("Version");
    }
}
