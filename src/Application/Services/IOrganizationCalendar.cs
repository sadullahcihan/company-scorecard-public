namespace CompanyScorecard.Application.Services;

/// <summary>
/// "Today" and local dates in the current organization's time zone (default Europe/Istanbul), from
/// <see cref="TimeProvider"/> only (docs/conventions.md, Data rules).
/// </summary>
public interface IOrganizationCalendar
{
    Task<DateOnly> TodayAsync(CancellationToken cancellationToken);

    /// <summary>The calendar date of an instant in the organization's time zone.</summary>
    Task<DateOnly> ToLocalDateAsync(DateTimeOffset instant, CancellationToken cancellationToken);

    /// <summary>The instant of local midnight (00:00) at the start of <paramref name="date"/> in the organization's time zone.</summary>
    Task<DateTimeOffset> StartOfDayAsync(DateOnly date, CancellationToken cancellationToken);
}
