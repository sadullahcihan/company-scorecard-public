using CompanyScorecard.Application.Features.Quotes;

namespace CompanyScorecard.Application.Features.Scorecard;

/// <summary>
/// The age buckets of the open pipeline (spec 0008, requirement 2): 0–30, 31–60, 61+ whole local days since
/// first sending. A quote is aged ≤ 30 exactly when it was sent on or after local midnight of today − 30, and
/// ≤ 60 when sent on or after local midnight of today − 60 — the same rule as <see cref="QuoteAging.AgeDays"/>,
/// expressed as instants so the database compares <c>sent_at</c> without computing ages.
/// </summary>
public static class AgingBuckets
{
    public const string Young = "0-30";
    public const string Middle = "31-60";
    public const string Old = "61+";

    public const int YoungMaxDays = 30;
    public const int MiddleMaxDays = 60;

    /// <summary>Local dates whose midnights cut the buckets: sent on/after <see cref="YoungFrom"/> = 0–30, on/after <see cref="MiddleFrom"/> (and before the first) = 31–60.</summary>
    public sealed record CutOffs(DateOnly YoungFrom, DateOnly MiddleFrom);

    public static CutOffs CutOffsFor(DateOnly today) => new(today.AddDays(-YoungMaxDays), today.AddDays(-MiddleMaxDays));

    /// <summary>The bucket of an age in whole days.</summary>
    public static string OfAge(int ageDays) => ageDays <= YoungMaxDays ? Young : ageDays <= MiddleMaxDays ? Middle : Old;

    /// <summary>The bucket of a sending instant given the instants of the two cut-off midnights.</summary>
    public static string OfInstant(DateTimeOffset sentAt, DateTimeOffset youngFrom, DateTimeOffset middleFrom) =>
        sentAt >= youngFrom ? Young : sentAt >= middleFrom ? Middle : Old;
}
