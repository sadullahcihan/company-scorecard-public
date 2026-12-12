namespace CompanyScorecard.Application.Features.Quotes;

/// <summary>Age and expiry in whole local days of the organization (AC-8; the dates come from <c>IOrganizationCalendar</c>).</summary>
public static class QuoteAging
{
    /// <summary>Days from the local sending date (a draft: creation date) to local today; never negative.</summary>
    public static int AgeDays(DateOnly startedOn, DateOnly today) => Math.Max(0, today.DayNumber - startedOn.DayNumber);

    /// <summary>A passed validity date: the quote is valid through that date itself. Display only — the status does not change.</summary>
    public static bool IsExpired(DateOnly validUntil, DateOnly today) => validUntil < today;
}
