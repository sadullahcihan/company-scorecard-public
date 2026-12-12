using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Features.Scorecard.Constants;
using CompanyScorecard.Application.Features.Scorecard.Dtos;
using CompanyScorecard.Application.Features.Targets;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Scorecard.Queries.GetKarne;

/// <summary>
/// The Karne (spec 0008): every figure of the selected period from one server-side computation. All four
/// roles read it. <c>Period</c> is month, quarter or year and has no default — a missing or unknown value is a 400.
/// </summary>
public sealed record GetKarneScorecardQuery(string? Period) : IRequest<KarneResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetKarneScorecardQueryHandler(
    IOrganizationCalendar calendar,
    IScorecardRepository repository,
    JobAccessScope jobScope,
    ICurrentUser currentUser)
    : IRequestHandler<GetKarneScorecardQuery, KarneResponse>
{
    public async Task<KarneResponse> Handle(GetKarneScorecardQuery request, CancellationToken cancellationToken)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        var period = ScorecardPeriod.Of(request.Period!, today);
        var cutOffs = AgingBuckets.CutOffsFor(today);

        var monthStarts = new List<DateTimeOffset>(13);
        for (var month = 1; month <= 12; month++)
        {
            monthStarts.Add(await calendar.StartOfDayAsync(new DateOnly(today.Year, month, 1), cancellationToken));
        }

        monthStarts.Add(await calendar.StartOfDayAsync(new DateOnly(today.Year + 1, 1, 1), cancellationToken));

        var window = new AggregateWindow(
            today,
            await calendar.StartOfDayAsync(cutOffs.YoungFrom, cancellationToken),
            await calendar.StartOfDayAsync(cutOffs.MiddleFrom, cancellationToken),
            await calendar.StartOfDayAsync(period.From, cancellationToken),
            await calendar.StartOfDayAsync(period.To.AddDays(1), cancellationToken),
            monthStarts);

        var aggregate = await repository.GetQuoteAggregateAsync(window, cancellationToken);

        // Gelir − gider only for its allow-list (spec 0015, requirement 7) and the target band only for its own (spec 0016, requirement 10):
        // any other role gets null and those queries never run. The band's Tahsil edilen is the cash flow's figure, never a second query.
        var cashFlowFigures = IsIn(RoleSets.CashFlowReaders) || IsIn(RoleSets.TargetReaders)
            ? await repository.GetCashFlowAsync(period.From, period.To, cancellationToken)
            : null;
        var cashFlow = IsIn(RoleSets.CashFlowReaders) ? CashFlowOf(cashFlowFigures!) : null;
        var target = IsIn(RoleSets.TargetReaders) ? await GetTargetAsync(period, today, cashFlowFigures!.Collected.Amount, cancellationToken) : null;
        var overdue = await GetOverdueAsync(today, cancellationToken);

        var months = Enumerable.Range(1, 12)
            .Select(month => new KarneMonthResponse(
                month,
                new DateOnly(today.Year, month, 1) > today ? null : aggregate.MonthlyWon[month - 1]))
            .ToList();

        return new KarneResponse(
            new KarnePeriodResponse(period.Key, period.Label, period.From, period.To),
            aggregate.QuoteCount,
            new KarneOpenResponse(
                aggregate.Open.Count,
                aggregate.Open.Amount,
                aggregate.ExpiredCount,
                [
                    new KarneAgingBucketResponse(AgingBuckets.Young, aggregate.Young.Count, aggregate.Young.Amount),
                    new KarneAgingBucketResponse(AgingBuckets.Middle, aggregate.Middle.Count, aggregate.Middle.Amount),
                    new KarneAgingBucketResponse(AgingBuckets.Old, aggregate.Old.Count, aggregate.Old.Amount),
                ]),
            new KarneTotalResponse(aggregate.Won.Count, aggregate.Won.Amount),
            new KarneTotalResponse(aggregate.Lost.Count, aggregate.Lost.Amount),
            new KarneTotalResponse(aggregate.Abandoned.Count, aggregate.Abandoned.Amount),
            WinRate.Percent(aggregate.Won.Count, aggregate.Lost.Count),
            new KarneYearResponse(today.Year, aggregate.YearWonCount, months),
            cashFlow,
            overdue,
            target);
    }

    private bool IsIn(string[] roles) => currentUser.Role is { } role && roles.Contains(role.ToString(), StringComparer.Ordinal);

    private async Task<KarneTargetResponse> GetTargetAsync(ScorecardPeriod period, DateOnly today, decimal collected, CancellationToken cancellationToken)
    {
        var band = await repository.GetTargetBandAsync(
            period.From,
            period.To,
            await calendar.StartOfDayAsync(period.From, cancellationToken),
            cancellationToken);

        var months = Enumerable.Range(period.From.Month, period.To.Month - period.From.Month + 1).ToList();
        decimal? amount = TargetFigures.SumOrNull(months.Select(m => band.TargetByMonth.TryGetValue(m, out var t) ? t : (decimal?)null));
        var state = TargetFigures.State(amount, collected);
        return new KarneTargetResponse(
            amount,
            collected,
            TargetFigures.Percent(collected, amount),
            state is TargetFigures.StateBelow or TargetFigures.StateReached ? amount - collected : null,
            state is TargetFigures.StateExceeded ? collected - amount : null,
            state,
            TargetFigures.DaysLeft(today, period.To),
            band.ChangedDuringPeriod,
            months.Where(m => !band.TargetByMonth.ContainsKey(m)).ToList());
    }

    private static KarneCashFlowResponse CashFlowOf(CashFlowAggregate figures)
    {
        var result = KarneV2Figures.Result(figures.Collected.Amount, figures.Paid.Amount);
        return new KarneCashFlowResponse(
            figures.Collected.Amount,
            figures.Paid.Amount,
            result,
            KarneV2Figures.CashFlowNote(figures.AnyExpense, figures.Collected.Count, figures.Paid.Count, result));
    }

    private async Task<KarneOverdueResponse> GetOverdueAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var onlyResponsibleId = jobScope.OnlyResponsibleId;
        var figures = await repository.GetOverdueAsync(today, onlyResponsibleId, cancellationToken);
        return new KarneOverdueResponse(
            figures.Amount,
            figures.InvoiceCount,
            figures.JobCount,
            KarneV2Figures.OldestDays(today, figures.OldestDue),
            KarneV2Figures.OverdueNote(figures.InvoiceCount, figures.AnyInvoice),
            onlyResponsibleId is null ? KarneV2Figures.ScopeOrganization : KarneV2Figures.ScopeOwnJobs);
    }
}

public sealed class GetKarneScorecardQueryValidator : AbstractValidator<GetKarneScorecardQuery>
{
    public GetKarneScorecardQueryValidator()
    {
        RuleFor(q => q.Period).Must(ScorecardPeriod.IsKnownKey).WithMessage(ScorecardMessages.PeriodInvalid);
    }
}
