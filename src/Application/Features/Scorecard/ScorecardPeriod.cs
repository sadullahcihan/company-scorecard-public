using System.Globalization;

namespace CompanyScorecard.Application.Features.Scorecard;

/// <summary>
/// A calendar period of the Karne in the organization's local dates (spec 0008, requirement 7): month,
/// quarter or year containing "today". <see cref="To"/> is the last day of the period (inclusive), also
/// when it still lies in the future. Pure; the instants for queries come from <c>IOrganizationCalendar.StartOfDayAsync</c>.
/// </summary>
public sealed record ScorecardPeriod(string Key, string Label, DateOnly From, DateOnly To)
{
    public const string Month = "month";
    public const string Quarter = "quarter";
    public const string Year = "year";

    private static readonly string[] _monthNames =
        ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];

    public static bool IsKnownKey(string? key) => key is Month or Quarter or Year;

    /// <summary>The period of <paramref name="key"/> that contains <paramref name="today"/>; an unknown key is a programming error (the validator refuses it first).</summary>
    public static ScorecardPeriod Of(string key, DateOnly today)
    {
        var year = today.Year;
        switch (key)
        {
            case Month:
                return new ScorecardPeriod(
                    key,
                    string.Create(CultureInfo.InvariantCulture, $"{_monthNames[today.Month - 1]} {year}"),
                    new DateOnly(year, today.Month, 1),
                    new DateOnly(year, today.Month, DateTime.DaysInMonth(year, today.Month)));
            case Quarter:
                var quarter = (today.Month - 1) / 3 + 1;
                var firstMonth = (quarter - 1) * 3 + 1;
                return new ScorecardPeriod(
                    key,
                    string.Create(CultureInfo.InvariantCulture, $"{year} {quarter}. çeyrek"),
                    new DateOnly(year, firstMonth, 1),
                    new DateOnly(year, firstMonth + 2, DateTime.DaysInMonth(year, firstMonth + 2)));
            case Year:
                return new ScorecardPeriod(key, string.Create(CultureInfo.InvariantCulture, $"{year} yılı"), new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
            default:
                throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown period key.");
        }
    }
}
