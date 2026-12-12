namespace CompanyScorecard.Application.Features.Targets;

/// <summary>
/// The pure figures of Hedefler and the Karne band (spec 0016): differences, percentages, the band state, days left and the sums of months.
/// Money is decimal and added exactly; the server computes every figure and the page only formats it (requirement 12).
/// </summary>
public static class TargetFigures
{
    public const string StateBelow = "BELOW";
    public const string StateReached = "REACHED";
    public const string StateExceeded = "EXCEEDED";
    public const string StateNoTarget = "NO_TARGET";
    public const string StateZeroTarget = "ZERO_TARGET";

    /// <summary>Fark = Tahsil edilen − Hedef.</summary>
    public static decimal Difference(decimal collected, decimal target) => collected - target;

    /// <summary>
    /// Tahsil edilen ÷ Hedef as a whole percent, halves away from zero (1/8 → 13, 1/200 → 1, 1/201 → 0); null when there is no
    /// target or the target is ₺0 (never a division by zero).
    /// </summary>
    public static int? Percent(decimal collected, decimal? target) =>
        target is null or 0m ? null : (int)Math.Round(collected * 100m / target.Value, 0, MidpointRounding.AwayFromZero);

    /// <summary>The band state of a period's target sum against its Tahsil edilen.</summary>
    public static string State(decimal? target, decimal collected) =>
        target is null ? StateNoTarget
        : target == 0m ? StateZeroTarget
        : collected > target ? StateExceeded
        : collected == target ? StateReached
        : StateBelow;

    /// <summary>Days left in the period, today included: the last day − today + 1 (1 on the last day).</summary>
    public static int DaysLeft(DateOnly today, DateOnly periodEnd) => periodEnd.DayNumber - today.DayNumber + 1;

    /// <summary>A month that has not begun has no Tahsil edilen yet ("—").</summary>
    public static bool NotBegun(DateOnly monthStart, DateOnly today) => monthStart > today;

    /// <summary>The sum of the values that exist; null when none does (a month without a target adds nothing, never ₺0).</summary>
    public static decimal? SumOrNull(IEnumerable<decimal?> values)
    {
        decimal? sum = null;
        foreach (var value in values)
        {
            if (value is { } amount)
            {
                sum = (sum ?? 0m) + amount;
            }
        }

        return sum;
    }
}
