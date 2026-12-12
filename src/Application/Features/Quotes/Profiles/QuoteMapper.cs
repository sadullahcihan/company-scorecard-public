using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Rules;

namespace CompanyScorecard.Application.Features.Quotes.Profiles;

/// <summary>
/// Hand-written mapping of read projections to API responses. Not Mapperly: the fields depend on
/// computed local dates (age, expiry) and on the draft's R0 living on the quote row.
/// </summary>
public sealed class QuoteMapper
{
    public QuoteListItemResponse ToListItem(QuoteView view, DateOnly startedOn, DateOnly today)
    {
        var quote = view.Quote;
        var open = QuoteStatusTransitions.IsOpen(quote.Status);
        return new QuoteListItemResponse(
            quote.Id,
            quote.Number,
            quote.Title,
            new QuoteCustomerResponse(quote.CustomerId, view.CustomerTitle),
            new PersonResponse(quote.ResponsibleUserId, view.ResponsibleName),
            quote.CurrentRevision,
            quote.Amount,
            quote.Status,
            open ? QuoteAging.AgeDays(startedOn, today) : null,
            open && QuoteAging.IsExpired(quote.ValidUntil, today),
            quote.ValidUntil,
            quote.LastChangedAt,
            quote.Version,
            quote.Status == Domain.Enums.QuoteStatus.Lost ? quote.LostReason : null);
    }

    public QuoteDetailResponse ToDetail(QuoteView view, IReadOnlyList<RevisionView> storedRevisions, JobLink? job, DateOnly startedOn, DateOnly today)
    {
        var quote = view.Quote;
        var item = ToListItem(view, startedOn, today);
        return new QuoteDetailResponse(
            item.Id,
            item.Number,
            item.Title,
            item.Customer,
            item.Responsible,
            item.CurrentRevision,
            item.Amount,
            item.Status,
            item.AgeDays,
            item.IsExpired,
            item.ValidUntil,
            item.LastChangedAt,
            item.Version,
            quote.ScopeNote,
            quote.CreatedAt,
            quote.SentAt,
            quote.ClosedAt,
            quote.ClosedByUserId is { } closedBy ? new PersonResponse(closedBy, view.ClosedByName ?? string.Empty) : null,
            quote.LostReason,
            quote.LostNote,
            quote.ContractAmount,
            job is null ? null : new JobQuoteResponse(job.Id, job.Number),
            BuildRevisions(view, storedRevisions));
    }

    /// <summary>A draft has no stored revision yet: its terms on the quote row are R0 (written once, when the quote leaves DRAFT).</summary>
    private static List<QuoteRevisionResponse> BuildRevisions(QuoteView view, IReadOnlyList<RevisionView> stored)
    {
        var quote = view.Quote;
        if (quote.Status == Domain.Enums.QuoteStatus.Draft)
        {
            return
            [
                new QuoteRevisionResponse(
                    0,
                    quote.Amount,
                    quote.ValidUntil,
                    quote.ScopeNote,
                    null,
                    quote.CreatedAt,
                    new PersonResponse(quote.ResponsibleUserId, view.ResponsibleName),
                    true),
            ];
        }

        return stored
            .OrderBy(r => r.Revision.Number)
            .Select(r => new QuoteRevisionResponse(
                r.Revision.Number,
                r.Revision.Amount,
                r.Revision.ValidUntil,
                r.Revision.ScopeNote,
                r.Revision.ChangeNote,
                r.Revision.CreatedAt,
                new PersonResponse(r.Revision.CreatedByUserId, r.CreatedByName),
                r.Revision.Number == quote.CurrentRevision))
            .ToList();
    }
}
