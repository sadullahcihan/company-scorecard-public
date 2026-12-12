using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Features.Quotes.Profiles;
using CompanyScorecard.Application.Features.Quotes.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Quotes;

/// <summary>
/// Builds quote responses (list and detail) from the repository and the organization's calendar.
/// Used by the queries and by every command, so a write answers with the same detail a read shows.
/// </summary>
public sealed class QuoteReader(
    IQuoteRepository quoteRepository,
    IJobRepository jobRepository,
    JobAccessScope jobScope,
    IOrganizationCalendar calendar,
    QuoteMapper mapper,
    QuoteBusinessRules rules)
{
    public const int PageSize = 50;

    public async Task<QuoteDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var view = await quoteRepository.GetViewByIdAsync(id, cancellationToken);
        return await BuildDetailAsync(view, cancellationToken);
    }

    public async Task<QuoteDetailResponse> GetDetailByNumberAsync(string number, CancellationToken cancellationToken)
    {
        var view = await quoteRepository.GetViewByNumberAsync(number, cancellationToken);
        return await BuildDetailAsync(view, cancellationToken);
    }

    public async Task<QuoteListResponse> GetListAsync(QuoteListFilter filter, int pageIndex, CancellationToken cancellationToken)
    {
        var page = await quoteRepository.GetListAsync(filter, pageIndex, PageSize, cancellationToken);
        var today = await calendar.TodayAsync(cancellationToken);

        var items = new List<QuoteListItemResponse>(page.Items.Count);
        foreach (var view in page.Items)
        {
            items.Add(mapper.ToListItem(view, await StartedOnAsync(view, cancellationToken), today));
        }

        var pages = (int)Math.Ceiling(page.Count / (double)PageSize);
        return new QuoteListResponse(items, pageIndex, PageSize, page.Count, pages, pageIndex > 0, pageIndex + 1 < pages, page.TotalAmount);
    }

    private async Task<QuoteDetailResponse> BuildDetailAsync(QuoteView? view, CancellationToken cancellationToken)
    {
        rules.QuoteShouldExist(view);
        var revisions = await quoteRepository.GetRevisionViewsAsync(view.Quote.Id, cancellationToken);
        var today = await calendar.TodayAsync(cancellationToken);

        // A won quote shows its job to the people who may see that job (Sales: only when responsible for it).
        var job = view.Quote.Status == QuoteStatus.Won
            ? await jobRepository.GetLinkByQuoteIdAsync(view.Quote.Id, jobScope.OnlyResponsibleId, cancellationToken)
            : null;
        return mapper.ToDetail(view, revisions, job, await StartedOnAsync(view, cancellationToken), today);
    }

    /// <summary>The age starts at the first sending; a draft's at its creation.</summary>
    private Task<DateOnly> StartedOnAsync(QuoteView view, CancellationToken cancellationToken) =>
        calendar.ToLocalDateAsync(view.Quote.SentAt ?? view.Quote.CreatedAt, cancellationToken);
}
