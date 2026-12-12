using System.Text.Json;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Features.Targets;

/// <summary>
/// Builds the Hedefler read model of one year (spec 0016, requirements 2, 3 and 6) for the query and for the save's answer: monthly
/// targets and Tahsil edilen, quarter and year sums, last year's months and the change history grouped per save. Every figure is
/// computed here, in decimal; the page formats.
/// </summary>
public sealed class TargetYearReader(
    ITargetRepository targets,
    IEventLogRepository eventLog,
    IOrganizationCalendar calendar,
    ICurrentUser currentUser)
{
    public const int HistoryLimit = 1000;

    public async Task<TargetYearResponse> ReadAsync(int year, DateOnly today, IReadOnlyList<int> changedMonths, CancellationToken cancellationToken)
    {
        var header = await targets.GetYearAsync(year, cancellationToken);
        var rows = header is null ? [] : await targets.GetTargetsAsync(header.Id, cancellationToken);
        var targetByMonth = rows.ToDictionary(t => t.Month.Month, t => t.Amount);
        var collected = await targets.GetMonthlyCollectedAsync(year - 1, year, cancellationToken);

        var months = new List<TargetMonthResponse>(12);
        for (var month = 1; month <= 12; month++)
        {
            var monthStart = new DateOnly(year, month, 1);
            decimal? target = targetByMonth.TryGetValue(month, out var amount) ? amount : null;
            decimal? actual = TargetFigures.NotBegun(monthStart, today) ? null : collected.GetValueOrDefault((year, month));
            months.Add(new TargetMonthResponse(
                month,
                target,
                actual,
                target is { } t && actual is { } a ? TargetFigures.Difference(a, t) : null,
                actual is { } c ? TargetFigures.Percent(c, target) : null,
                today.Year == year && today.Month == month,
                collected.GetValueOrDefault((year - 1, month))));
        }

        var quarters = Enumerable.Range(0, 4).Select(q => Quarter(q, months)).ToList();
        var yearTarget = TargetFigures.SumOrNull(months.Select(m => m.Target));
        var yearCollected = TargetFigures.SumOrNull(months.Select(m => m.Collected));
        var totals = new TargetTotalsResponse(
            yearTarget,
            yearCollected,
            yearTarget is { } yt && yearCollected is { } ya ? TargetFigures.Difference(ya, yt) : null,
            yearCollected is { } yc ? TargetFigures.Percent(yc, yearTarget) : null,
            months.Sum(m => m.PreviousYearCollected));

        var history = header is null ? [] : await ReadHistoryAsync(header.Id, cancellationToken);
        var canEdit = currentUser.Role is { } role && RoleSets.TargetWriters.Contains(role.ToString(), StringComparer.Ordinal);
        return new TargetYearResponse(
            year,
            TargetYearWindow.Years(today),
            canEdit,
            header?.Version,
            targetByMonth.Count,
            totals,
            months,
            quarters,
            history,
            changedMonths);
    }

    private static TargetQuarterResponse Quarter(int index, List<TargetMonthResponse> months)
    {
        var slice = months.Skip(index * 3).Take(3).ToList();
        var target = TargetFigures.SumOrNull(slice.Select(m => m.Target));
        var actual = TargetFigures.SumOrNull(slice.Select(m => m.Collected));
        return new TargetQuarterResponse(
            index + 1,
            target,
            actual,
            target is { } t && actual is { } a ? TargetFigures.Difference(a, t) : null,
            actual is { } c ? TargetFigures.Percent(c, target) : null,
            slice.Any(m => m.InProgress),
            slice.Sum(m => m.PreviousYearCollected));
    }

    private async Task<IReadOnlyList<TargetHistoryGroupResponse>> ReadHistoryAsync(Guid targetYearId, CancellationToken cancellationToken)
    {
        var events = await eventLog.GetLatestAsync(TargetEventWriter.EntityType, targetYearId, HistoryLimit, cancellationToken);
        var groups = new List<TargetHistoryGroupResponse>();
        foreach (var group in events.GroupBy(e => (e.Entry.CreatedAt, e.Entry.ActorUserId)))
        {
            var savedLocal = await calendar.ToLocalDateAsync(group.Key.CreatedAt, cancellationToken);
            var changes = group
                .Select(e => ToChange(e.Entry, savedLocal))
                .OfType<TargetChangeResponse>()
                .OrderBy(c => c.Month)
                .ToList();
            groups.Add(new TargetHistoryGroupResponse(group.Key.CreatedAt, group.First().ActorName, changes));
        }

        return groups;
    }

    /// <summary>One event as a change; an entry whose detail or payload is not ours is skipped (never trusted, never thrown on).</summary>
    private static TargetChangeResponse? ToChange(EventLog entry, DateOnly savedLocal)
    {
        var detail = entry.Detail;
        if (detail is null || !detail.StartsWith(TargetEventWriter.DetailPrefix, StringComparison.Ordinal)
            || !DateOnly.TryParseExact(detail[TargetEventWriter.DetailPrefix.Length..] + "-01", "yyyy-MM-dd", out var monthStart)
            || entry.Payload is null)
        {
            return null;
        }

        using var payload = JsonDocument.Parse(entry.Payload);
        return new TargetChangeResponse(
            monthStart.Month,
            AmountOf(payload.RootElement, "old"),
            AmountOf(payload.RootElement, "new"),
            savedLocal >= monthStart);
    }

    private static decimal? AmountOf(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : null;
}
