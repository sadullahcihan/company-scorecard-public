using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;

namespace CompanyScorecard.Application.Features.Jobs.Profiles;

/// <summary>
/// Hand-written mapping of read projections to API responses (like <c>QuoteMapper</c>, not Mapperly: the detail's figures
/// come from the pure rules in Domain over the job's stored facts, in C#, for the one job; the list's from SQL).
/// </summary>
public sealed class JobMapper
{
    public JobListItemResponse ToListItem(JobListRow row)
    {
        var job = row.View.Job;
        return new JobListItemResponse(
            job.Id,
            job.Number,
            job.Title,
            new QuoteCustomerResponse(job.CustomerId, row.View.CustomerTitle),
            new PersonResponse(job.ResponsibleUserId, row.View.ResponsibleName),
            new JobQuoteResponse(job.QuoteId, row.View.QuoteNumber),
            job.ContractAmount,
            row.Invoiced,
            row.Collected,
            JobFigures.Remaining(job.ContractAmount, row.Collected),
            row.Overdue,
            row.Overdue > 0m,
            row.IsCompleted ? JobStatus.Completed : JobStatus.Active,
            row.HasPlan,
            job.LastChangedAt);
    }

    public JobDetailResponse ToDetail(JobView view, JobFacts facts, IReadOnlyList<EventView> history, DateOnly today)
    {
        var job = view.Job;
        var collectionsOf = facts.Collections.ToLookup(c => c.Collection.InvoiceId);
        var invoicesOf = facts.Invoices.ToLookup(i => i.Invoice.PlanItemId);

        var items = new List<PlanItemResponse>(facts.Items.Count);
        var activeInvoices = new List<InvoiceFact>();
        var itemStates = new List<PlanItemState>(facts.Items.Count);

        foreach (var item in facts.Items.OrderBy(i => i.ExpectedDate).ThenBy(i => i.Position))
        {
            var invoiceResponses = new List<InvoiceResponse>();
            InvoiceFact? active = null;
            foreach (var row in invoicesOf[item.Id].OrderBy(i => i.Invoice.InvoiceDate).ThenBy(i => i.Invoice.CreatedAt).ThenBy(i => i.Invoice.Id))
            {
                var invoice = row.Invoice;
                var collections = collectionsOf[invoice.Id].OrderBy(c => c.Collection.CollectionDate).ThenBy(c => c.Collection.CreatedAt).ThenBy(c => c.Collection.Id).ToList();
                var isActive = invoice.CancelledAt is null;
                var collected = isActive ? collections.Where(c => c.Collection.CancelledAt is null).Sum(c => c.Collection.Amount) : 0m;
                var remaining = isActive ? invoice.Amount - collected : 0m;
                if (isActive)
                {
                    active = new InvoiceFact(invoice.Amount, collected, invoice.DueDate);
                    activeInvoices.Add(active.Value);
                }

                invoiceResponses.Add(new InvoiceResponse(
                    invoice.Id,
                    invoice.Number,
                    invoice.InvoiceDate,
                    invoice.Amount,
                    invoice.PaymentTermDays,
                    invoice.DueDate,
                    collected,
                    remaining,
                    isActive && Overdue.IsOverdue(invoice.DueDate, remaining, today),
                    isActive ? Overdue.DaysOverdue(invoice.DueDate, remaining, today) : 0,
                    new PersonResponse(invoice.CreatedByUserId, row.CreatedByName),
                    ToCancellation(invoice.CancelledAt, invoice.CancelledByUserId, row.CancelledByName, invoice.CancelReason),
                    collections.Select(ToCollection).ToList()));
            }

            var state = PlanItemStates.StateOf(active?.Amount, active?.Collected ?? 0m);
            itemStates.Add(state);
            var itemCollected = active?.Collected ?? 0m;
            items.Add(new PlanItemResponse(
                item.Id,
                item.Position,
                item.Name,
                item.Type,
                item.ExpectedDate,
                item.Amount,
                state,
                state == PlanItemState.Planned && item.ExpectedDate < today,
                itemCollected,
                item.Amount - itemCollected,
                invoiceResponses));
        }

        var hasPlan = facts.Items.Count > 0;
        var planAmount = facts.Items.Sum(i => i.Amount);
        var invoiced = JobFigures.Invoiced(activeInvoices);
        var collectedTotal = JobFigures.Collected(activeInvoices);
        var overdue = JobFigures.OverdueAmount(activeInvoices, today);

        return new JobDetailResponse(
            job.Id,
            job.Number,
            job.Title,
            new QuoteCustomerResponse(job.CustomerId, view.CustomerTitle),
            new PersonResponse(job.ResponsibleUserId, view.ResponsibleName),
            new JobQuoteResponse(job.QuoteId, view.QuoteNumber),
            job.ContractAmount,
            invoiced,
            collectedTotal,
            JobFigures.Remaining(job.ContractAmount, collectedTotal),
            overdue,
            overdue > 0m,
            JobFigures.StatusOf(job.ContractAmount, hasPlan, planAmount, itemStates),
            hasPlan,
            job.LastChangedAt,
            job.PaymentTermDays,
            job.Version,
            planAmount,
            JobFigures.PlanDifference(job.ContractAmount, planAmount),
            items,
            history
                .Select(h => new JobHistoryResponse(
                    h.Entry.Event,
                    h.Entry.Detail,
                    h.Entry.CreatedAt,
                    h.Entry.ActorUserId is { } actor ? new PersonResponse(actor, h.ActorName ?? string.Empty) : null))
                .ToList());
    }

    private static CollectionResponse ToCollection(CollectionRow row) =>
        new(
            row.Collection.Id,
            row.Collection.CollectionDate,
            row.Collection.Amount,
            row.Collection.Note,
            new PersonResponse(row.Collection.CreatedByUserId, row.CreatedByName),
            ToCancellation(row.Collection.CancelledAt, row.Collection.CancelledByUserId, row.CancelledByName, row.Collection.CancelReason));

    private static CancellationResponse? ToCancellation(DateTimeOffset? at, Guid? by, string? byName, string? reason) =>
        at is { } cancelledAt
            ? new CancellationResponse(cancelledAt, new PersonResponse(by ?? Guid.Empty, byName ?? string.Empty), reason ?? string.Empty)
            : null;
}
