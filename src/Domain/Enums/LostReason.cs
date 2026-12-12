namespace CompanyScorecard.Domain.Enums;

/// <summary>BR-4: why a quote was lost. Serialized as PRICE, COMPETITOR, TIMING, OTHER.</summary>
public enum LostReason
{
    Price = 1,
    Competitor = 2,
    Timing = 3,
    Other = 4,
}
