namespace CompanyScorecard.Domain.Enums;

/// <summary>How a sent or draft quote is closed. Serialized as WON, LOST, ABANDONED.</summary>
public enum CloseOutcome
{
    Won = 1,
    Lost = 2,
    Abandoned = 3,
}
