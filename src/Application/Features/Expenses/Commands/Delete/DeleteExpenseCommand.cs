using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Expenses.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Expenses.Commands.Delete;

/// <summary>
/// Deletes an expense for real (spec 0010 requirement 8): the row goes, its values stay in the event log entry's <c>old</c>.
/// Carries the version the caller read: a stale one is a 409; an expense already gone is a 404.
/// </summary>
public sealed record DeleteExpenseCommand(Guid Id, uint? Version) : IRequest, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.ExpenseWriters;
}

public sealed class DeleteExpenseCommandHandler(
    IExpenseRepository expenseRepository,
    IOrganizationCalendar calendar,
    ExpenseBusinessRules rules,
    ExpenseEventWriter eventWriter) : IRequestHandler<DeleteExpenseCommand>
{
    public async Task Handle(DeleteExpenseCommand request, CancellationToken cancellationToken)
    {
        var expense = await expenseRepository.GetByIdAsync(request.Id, cancellationToken);
        rules.ExpenseShouldExist(expense);
        var version = request.Version!.Value;
        rules.ExpenseShouldBeAtVersion(expense, version);

        var today = await calendar.TodayAsync(cancellationToken);
        var before = ExpenseSnapshot.Of(expense);
        await eventWriter.WriteAsync(
            ExpenseEventWriter.ExpenseEntityType,
            expense.Id,
            ExpenseEventType.ExpenseDeleted,
            ExpenseEventDetails.Of(before),
            ExpensePayload.Build(before, null, PastPeriod.IsPastPeriodEdit(before.ExpenseDate, null, today)),
            cancellationToken);
        expenseRepository.Remove(expense);
        expenseRepository.ExpectVersion(expense, version);
        await expenseRepository.SaveChangesAsync(cancellationToken);
    }
}

public sealed class DeleteExpenseCommandValidator : AbstractValidator<DeleteExpenseCommand>
{
    public DeleteExpenseCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Version).MustCarryAnExpenseVersion().OverridePropertyName("Version");
    }
}
