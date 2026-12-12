using CompanyScorecard.Application.Features.Targets;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

/// <summary>
/// The Karne aggregates: three queries on <c>context.Quotes</c> plus the Karne v2 cash-flow and overdue aggregates (tenant filter active, no raw SQL, no
/// <c>IgnoreQueryFilters</c>), every figure a SQL aggregate (T-3). Won sums the contract amount, lost and
/// abandoned the quote's current amount; the won predicates admit the WON status only.
/// </summary>
public class ScorecardRepository(ScorecardDbContext context) : IScorecardRepository
{
    public async Task<QuoteAggregate> GetQuoteAggregateAsync(AggregateWindow window, CancellationToken cancellationToken)
    {
        var today = window.Today;
        var young = window.YoungFrom;
        var middle = window.MiddleFrom;
        var periodFrom = window.PeriodFrom;
        var periodTo = window.PeriodToExclusive;
        var yearFrom = window.MonthStarts[0];
        var yearTo = window.MonthStarts[12];
        var m = window.MonthStarts;
        var (m1, m2, m3, m4, m5, m6, m7, m8, m9, m10, m11, m12, m13) = (m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12]);

        // (a) The open pipeline: SENT and REVISED_SENT only, at the current amount, with the aging split and the expired count.
        var open = await context.Quotes.AsNoTracking()
            .Where(q => q.Status == QuoteStatus.Sent || q.Status == QuoteStatus.RevisedSent)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Amount = g.Sum(q => q.Amount),
                YoungCount = g.Count(q => q.SentAt >= young),
                YoungAmount = g.Sum(q => q.SentAt >= young ? q.Amount : 0m),
                MiddleCount = g.Count(q => q.SentAt >= middle && q.SentAt < young),
                MiddleAmount = g.Sum(q => q.SentAt >= middle && q.SentAt < young ? q.Amount : 0m),
                OldCount = g.Count(q => q.SentAt < middle),
                OldAmount = g.Sum(q => q.SentAt < middle ? q.Amount : 0m),
                ExpiredCount = g.Count(q => q.ValidUntil < today),
            })
            .SingleOrDefaultAsync(cancellationToken);

        // (b) Quotes closed in the period's calendar year: the period's figures and the 12 monthly won sums.
        var closed = await context.Quotes.AsNoTracking()
            .Where(q => (q.Status == QuoteStatus.Won || q.Status == QuoteStatus.Lost || q.Status == QuoteStatus.Abandoned)
                && q.ClosedAt >= yearFrom && q.ClosedAt < yearTo)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                YearWonCount = g.Count(q => q.Status == QuoteStatus.Won),
                WonCount = g.Count(q => q.Status == QuoteStatus.Won && q.ClosedAt >= periodFrom && q.ClosedAt < periodTo),
                WonAmount = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= periodFrom && q.ClosedAt < periodTo ? q.ContractAmount ?? 0m : 0m),
                LostCount = g.Count(q => q.Status == QuoteStatus.Lost && q.ClosedAt >= periodFrom && q.ClosedAt < periodTo),
                LostAmount = g.Sum(q => q.Status == QuoteStatus.Lost && q.ClosedAt >= periodFrom && q.ClosedAt < periodTo ? q.Amount : 0m),
                AbandonedCount = g.Count(q => q.Status == QuoteStatus.Abandoned && q.ClosedAt >= periodFrom && q.ClosedAt < periodTo),
                AbandonedAmount = g.Sum(q => q.Status == QuoteStatus.Abandoned && q.ClosedAt >= periodFrom && q.ClosedAt < periodTo ? q.Amount : 0m),
                M1 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m1 && q.ClosedAt < m2 ? q.ContractAmount ?? 0m : 0m),
                M2 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m2 && q.ClosedAt < m3 ? q.ContractAmount ?? 0m : 0m),
                M3 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m3 && q.ClosedAt < m4 ? q.ContractAmount ?? 0m : 0m),
                M4 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m4 && q.ClosedAt < m5 ? q.ContractAmount ?? 0m : 0m),
                M5 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m5 && q.ClosedAt < m6 ? q.ContractAmount ?? 0m : 0m),
                M6 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m6 && q.ClosedAt < m7 ? q.ContractAmount ?? 0m : 0m),
                M7 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m7 && q.ClosedAt < m8 ? q.ContractAmount ?? 0m : 0m),
                M8 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m8 && q.ClosedAt < m9 ? q.ContractAmount ?? 0m : 0m),
                M9 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m9 && q.ClosedAt < m10 ? q.ContractAmount ?? 0m : 0m),
                M10 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m10 && q.ClosedAt < m11 ? q.ContractAmount ?? 0m : 0m),
                M11 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m11 && q.ClosedAt < m12 ? q.ContractAmount ?? 0m : 0m),
                M12 = g.Sum(q => q.Status == QuoteStatus.Won && q.ClosedAt >= m12 && q.ClosedAt < m13 ? q.ContractAmount ?? 0m : 0m),
            })
            .SingleOrDefaultAsync(cancellationToken);

        // (c) Every quote of the organization (drives the "no quote at all" state).
        var quoteCount = await context.Quotes.AsNoTracking().CountAsync(cancellationToken);

        return new QuoteAggregate(
            open is null ? AmountTotal.Empty : new AmountTotal(open.Count, open.Amount),
            open is null ? AmountTotal.Empty : new AmountTotal(open.YoungCount, open.YoungAmount),
            open is null ? AmountTotal.Empty : new AmountTotal(open.MiddleCount, open.MiddleAmount),
            open is null ? AmountTotal.Empty : new AmountTotal(open.OldCount, open.OldAmount),
            open?.ExpiredCount ?? 0,
            closed is null ? AmountTotal.Empty : new AmountTotal(closed.WonCount, closed.WonAmount),
            closed is null ? AmountTotal.Empty : new AmountTotal(closed.LostCount, closed.LostAmount),
            closed is null ? AmountTotal.Empty : new AmountTotal(closed.AbandonedCount, closed.AbandonedAmount),
            closed?.YearWonCount ?? 0,
            closed is null
                ? new decimal[12]
                : [closed.M1, closed.M2, closed.M3, closed.M4, closed.M5, closed.M6, closed.M7, closed.M8, closed.M9, closed.M10, closed.M11, closed.M12],
            quoteCount);
    }

    public async Task<CashFlowAggregate> GetCashFlowAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var collected = await context.Collections.AsNoTracking()
            .Where(c => c.CancelledAt == null && c.CollectionDate >= from && c.CollectionDate <= to)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Amount = g.Sum(c => c.Amount) })
            .SingleOrDefaultAsync(cancellationToken);

        var paid = await context.Expenses.AsNoTracking()
            .Where(e => e.PaymentStatus == PaymentStatus.Paid && e.PaidOn >= from && e.PaidOn <= to)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Amount = g.Sum(e => e.Amount) })
            .SingleOrDefaultAsync(cancellationToken);

        var anyExpense = await context.Expenses.AsNoTracking().AnyAsync(cancellationToken);

        return new CashFlowAggregate(
            collected is null ? AmountTotal.Empty : new AmountTotal(collected.Count, collected.Amount),
            paid is null ? AmountTotal.Empty : new AmountTotal(paid.Count, paid.Amount),
            anyExpense);
    }

    public async Task<OverdueAggregate> GetOverdueAsync(DateOnly today, Guid? onlyResponsibleId, CancellationToken cancellationToken)
    {
        // The jobs-list overdue rule once more (JobRepository.GetListAsync): active invoice, due before today, remaining > 0.
        // KarneAgreementTests pins the two together. Sales scope = the job's current responsible (JobAccessScope).
        var jobs = onlyResponsibleId is { } responsibleId ? context.Jobs.Where(j => j.ResponsibleUserId == responsibleId) : context.Jobs;
        var invoices = from invoice in context.Invoices.AsNoTracking()
                       join job in jobs on invoice.JobId equals job.Id
                       select invoice;

        var overdue = await (from invoice in invoices
                             where invoice.CancelledAt == null && invoice.DueDate < today
                             let paid = context.Collections.Where(c => c.InvoiceId == invoice.Id && c.CancelledAt == null).Sum(c => (decimal?)c.Amount) ?? 0m
                             where invoice.Amount > paid
                             select new { invoice.JobId, invoice.DueDate, Remaining = invoice.Amount - paid })
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Amount = g.Sum(row => row.Remaining),
                Count = g.Count(),
                Jobs = g.Select(row => row.JobId).Distinct().Count(),
                Oldest = g.Min(row => row.DueDate),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (overdue is not null)
        {
            return new OverdueAggregate(overdue.Amount, overdue.Count, overdue.Jobs, overdue.Oldest, AnyInvoice: true);
        }

        return new OverdueAggregate(0m, 0, 0, null, await invoices.AnyAsync(cancellationToken));
    }

    public async Task<TargetBandAggregate> GetTargetBandAsync(DateOnly from, DateOnly to, DateTimeOffset changedFrom, CancellationToken cancellationToken)
    {
        // The period's collected-revenue targets (tenant filter on): a month without a target has no row and adds nothing (never ₺0).
        var rows = await context.Targets.AsNoTracking()
            .Join(context.TargetYears.AsNoTracking(), t => t.TargetYearId, y => y.Id, (t, y) => new { t.Month, t.Amount, y.Metric })
            .Where(r => r.Metric == TargetMetric.CollectedRevenue && r.Month >= from && r.Month <= to)
            .Select(r => new { r.Month, r.Amount })
            .ToListAsync(cancellationToken);

        // "Hedef dönem içinde değişti": any set, change or clear of the period's months recorded on or after its first local midnight (one indexed query).
        var details = new List<string>();
        for (var month = new DateOnly(from.Year, from.Month, 1); month <= to; month = month.AddMonths(1))
        {
            details.Add(TargetEventWriter.DetailOf(month.Year, month.Month));
        }

        var changed = await context.EventLogs.AsNoTracking()
            .AnyAsync(e => e.EntityType == TargetEventWriter.EntityType && e.CreatedAt >= changedFrom && details.Contains(e.Detail!), cancellationToken);

        return new TargetBandAggregate(rows.ToDictionary(r => r.Month.Month, r => r.Amount), changed);
    }
}
