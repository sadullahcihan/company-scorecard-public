using CompanyScorecard.Application.Features.Jobs.Dtos;
using CompanyScorecard.Application.Features.Jobs.Profiles;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;

namespace CompanyScorecard.Application.Features.Jobs;

/// <summary>
/// Builds job responses (list and detail) from the repository and the organization's calendar. Used by the queries and by
/// every command, so a write answers with the same detail a read shows. Every read carries the Sales scope.
/// </summary>
public sealed class JobReader(
    IJobRepository jobRepository,
    IEventLogRepository eventLogRepository,
    IOrganizationCalendar calendar,
    JobAccessScope scope,
    JobMapper mapper,
    JobBusinessRules rules)
{
    public const int PageSize = 50;

    /// <summary>The latest history entries shown on a job.</summary>
    public const int HistoryCount = 30;

    public async Task<JobDetailResponse> GetDetailAsync(Guid id, CancellationToken cancellationToken) =>
        await BuildDetailAsync(await jobRepository.GetViewByIdAsync(id, scope.OnlyResponsibleId, cancellationToken), cancellationToken);

    public async Task<JobDetailResponse> GetDetailByNumberAsync(string number, CancellationToken cancellationToken) =>
        await BuildDetailAsync(await jobRepository.GetViewByNumberAsync(number, scope.OnlyResponsibleId, cancellationToken), cancellationToken);

    public async Task<JobListResponse> GetListAsync(JobListFilter filter, int pageIndex, CancellationToken cancellationToken)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        var page = await jobRepository.GetListAsync(filter with { OnlyResponsibleId = scope.OnlyResponsibleId }, today, pageIndex, PageSize, cancellationToken);
        var pages = (int)Math.Ceiling(page.Count / (double)PageSize);
        return new JobListResponse(
            page.Items.Select(mapper.ToListItem).ToList(),
            pageIndex,
            PageSize,
            page.Count,
            pages,
            pageIndex > 0,
            pageIndex + 1 < pages,
            new JobTotalsResponse(page.Totals.ContractAmount, page.Totals.Invoiced, page.Totals.Collected, page.Totals.Overdue, page.Totals.OverdueJobCount));
    }

    private async Task<JobDetailResponse> BuildDetailAsync(JobView? view, CancellationToken cancellationToken)
    {
        rules.JobShouldExist(view);
        var facts = await jobRepository.GetFactsAsync(view.Job.Id, cancellationToken);
        var history = await eventLogRepository.GetLatestAsync(JobEventWriter.EntityType, view.Job.Id, HistoryCount, cancellationToken);
        var today = await calendar.TodayAsync(cancellationToken);
        return mapper.ToDetail(view, facts, history, today);
    }
}
