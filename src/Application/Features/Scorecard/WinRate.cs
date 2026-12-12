namespace CompanyScorecard.Application.Features.Scorecard;

/// <summary>Win rate = won / (won + lost) by count (abandoned quotes are not in it), a whole percent (spec 0008, requirement 5).</summary>
public static class WinRate
{
    /// <summary>Null when no quote was won or lost (no division). Computed in decimal, halves away from zero (1/8 → 13).</summary>
    public static int? Percent(int won, int lost)
    {
        var concluded = won + lost;
        if (concluded == 0)
        {
            return null;
        }

        return (int)Math.Round(100m * won / concluded, MidpointRounding.AwayFromZero);
    }
}
