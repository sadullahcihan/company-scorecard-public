using CompanyScorecard.Application.Features.Scorecard;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>
/// The period filter of the expense list (spec 0010, requirement 5): the Karne's month, quarter and year
/// (<see cref="ScorecardPeriod"/>, local calendar dates, last day inclusive) plus <c>all</c> with no dates.
/// An expense belongs to a period by its expense date. Pure.
/// </summary>
public sealed record ExpensePeriod(string Key, string Label, DateOnly? From, DateOnly? To)
{
    public const string All = "all";
    public const string AllLabel = "Tüm zamanlar";

    public static bool IsKnownKey(string? key) => key is All || ScorecardPeriod.IsKnownKey(key);

    /// <summary>The period of <paramref name="key"/> containing <paramref name="today"/>; an unknown key is a programming error (the validator refuses it first).</summary>
    public static ExpensePeriod Of(string key, DateOnly today)
    {
        if (key == All)
        {
            return new ExpensePeriod(All, AllLabel, null, null);
        }

        var period = ScorecardPeriod.Of(key, today);
        return new ExpensePeriod(period.Key, period.Label, period.From, period.To);
    }

    /// <summary>True when the expense date lies in the period; <c>all</c> contains every date.</summary>
    public bool Contains(DateOnly expenseDate) =>
        (From is null || expenseDate >= From) && (To is null || expenseDate <= To);
}
