namespace CompanyScorecard.Domain.Enums;

/// <summary>What an event log entry about a quote records (BR-14).</summary>
public enum QuoteEventType
{
    Created = 1,
    Sent = 2,
    Revised = 3,
    Won = 4,
    Lost = 5,
    Abandoned = 6,
}
