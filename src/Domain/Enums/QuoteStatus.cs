namespace CompanyScorecard.Domain.Enums;

/// <summary>BR-2. Serialized by the API as DRAFT, SENT, REVISED_SENT, WON, LOST, ABANDONED.</summary>
public enum QuoteStatus
{
    Draft = 1,
    Sent = 2,
    RevisedSent = 3,
    Won = 4,
    Lost = 5,
    Abandoned = 6,
}
