using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Domain.Rules;

/// <summary>
/// BR-2 as a pure table: DRAFT → SENT → (REVISED_SENT) → WON | LOST | ABANDONED; a draft may also be
/// abandoned. A further revision keeps REVISED_SENT. Every other transition is rejected.
/// </summary>
public static class QuoteStatusTransitions
{
    public static bool CanTransition(QuoteStatus from, QuoteStatus to) => from switch
    {
        QuoteStatus.Draft => to is QuoteStatus.Sent or QuoteStatus.Abandoned,
        QuoteStatus.Sent or QuoteStatus.RevisedSent =>
            to is QuoteStatus.RevisedSent or QuoteStatus.Won or QuoteStatus.Lost or QuoteStatus.Abandoned,
        _ => false,
    };

    /// <summary>Draft, sent or revised: the pipeline's open quotes (spec 0006, requirement 7).</summary>
    public static bool IsOpen(QuoteStatus status) => status is QuoteStatus.Draft or QuoteStatus.Sent or QuoteStatus.RevisedSent;

    public static bool IsClosed(QuoteStatus status) => !IsOpen(status);

    /// <summary>A quote that has been sent (GÖNDERİLDİ or REVİZYONDA): changes are new revisions.</summary>
    public static bool IsSent(QuoteStatus status) => status is QuoteStatus.Sent or QuoteStatus.RevisedSent;

    public static QuoteStatus StatusFor(CloseOutcome outcome) => outcome switch
    {
        CloseOutcome.Won => QuoteStatus.Won,
        CloseOutcome.Lost => QuoteStatus.Lost,
        CloseOutcome.Abandoned => QuoteStatus.Abandoned,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown close outcome."),
    };
}
