namespace CompanyScorecard.Domain.Enums;

/// <summary>What an event log entry about the organization profile records (BR-14, spec 0011 requirement 7).</summary>
public enum OrganizationEventType
{
    NameChanged = 1,
    FiscalYearStartChanged = 2,
}
