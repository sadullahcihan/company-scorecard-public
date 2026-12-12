namespace CompanyScorecard.Domain.Enums;

/// <summary>What an event log entry about a target month records (BR-11, BR-14, spec 0016 requirement 6).</summary>
public enum TargetEventType
{
    TargetSet = 1,
    TargetChanged = 2,
    TargetCleared = 3,
}
