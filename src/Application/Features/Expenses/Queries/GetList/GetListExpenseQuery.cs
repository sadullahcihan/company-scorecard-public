using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Application.Features.Expenses.Dtos;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Expenses.Queries.GetList;

/// <summary>
/// Giderler (spec 0010 requirements 5 and 6). <c>Period</c> is month, quarter, year or all and has no default — a missing or
/// unknown value is a 400 (as the Karne). <c>Payment</c> is all (default), paid, toPay or overdue; <c>Job</c> is a job id,
/// <c>general</c> (no job) or omitted. Page size 50, newest expense date first. Sales sees only expenses of its own jobs
/// (<see cref="Jobs.JobAccessScope"/>), in the page and in every total.
/// </summary>
public sealed record GetListExpenseQuery(string? Period, Guid? CategoryId, string? Payment, string? Job, string? Search, int PageIndex = 0)
    : IRequest<ExpenseListResponse>, ISecuredRequest
{
    public const string General = "general";

    public string[] Roles => RoleSets.Readers;
}

public sealed class GetListExpenseQueryHandler(ExpenseReader reader, IOrganizationCalendar calendar) : IRequestHandler<GetListExpenseQuery, ExpenseListResponse>
{
    public async Task<ExpenseListResponse> Handle(GetListExpenseQuery request, CancellationToken cancellationToken)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        var payment = request.Payment switch
        {
            "paid" => ExpensePaymentFilter.Paid,
            "toPay" => ExpensePaymentFilter.ToPay,
            "overdue" => ExpensePaymentFilter.Overdue,
            _ => ExpensePaymentFilter.All,
        };
        var (jobKind, jobId) = request.Job switch
        {
            null or "" => (ExpenseJobFilterKind.Any, (Guid?)null),
            GetListExpenseQuery.General => (ExpenseJobFilterKind.General, null),
            var text => (ExpenseJobFilterKind.One, Guid.Parse(text)),
        };
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var filter = new ExpenseListFilter(ExpensePeriod.Of(request.Period!, today), request.CategoryId, payment, jobKind, jobId, search, null);
        return await reader.GetListAsync(filter, request.PageIndex, cancellationToken);
    }
}

public sealed class GetListExpenseQueryValidator : AbstractValidator<GetListExpenseQuery>
{
    /// <summary>Keeps pageIndex * 50 far from int overflow.</summary>
    public const int MaxPageIndex = 100_000;

    public GetListExpenseQueryValidator()
    {
        RuleFor(q => q.Period).Must(ExpensePeriod.IsKnownKey).WithMessage(ExpensesMessages.PeriodInvalid);
        RuleFor(q => q.Payment).Must(payment => payment is null or "all" or "paid" or "toPay" or "overdue").WithMessage(ExpensesMessages.PaymentFilterInvalid);
        RuleFor(q => q.Job).Must(job => string.IsNullOrEmpty(job) || job == GetListExpenseQuery.General || Guid.TryParse(job, out _)).WithMessage(ExpensesMessages.JobFilterInvalid);
        RuleFor(q => q.Search).MaximumLength(200).WithMessage(ExpensesMessages.SearchTooLong);
        RuleFor(q => q.PageIndex).InclusiveBetween(0, MaxPageIndex).WithMessage(ExpensesMessages.PageIndexInvalid);
    }
}
