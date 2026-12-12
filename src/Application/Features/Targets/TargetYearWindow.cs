namespace CompanyScorecard.Application.Features.Targets;

/// <summary>The years the Hedefler screen offers: the previous, the current and the next calendar year of the organization's "today" (spec 0016, requirement 1).</summary>
public static class TargetYearWindow
{
    public const string CurrentKey = "current";

    public static IReadOnlyList<int> Years(DateOnly today) => [today.Year - 1, today.Year, today.Year + 1];

    public static bool IsInside(int year, DateOnly today) => year >= today.Year - 1 && year <= today.Year + 1;

    /// <summary>The year of a <c>year</c> parameter: "current" or four digits. Null when it is neither (the window itself is checked with <see cref="IsInside"/>).</summary>
    public static int? Parse(string? text, DateOnly today)
    {
        if (text == CurrentKey)
        {
            return today.Year;
        }

        return text is { Length: 4 } && text.All(char.IsAsciiDigit) ? int.Parse(text, System.Globalization.CultureInfo.InvariantCulture) : null;
    }
}
