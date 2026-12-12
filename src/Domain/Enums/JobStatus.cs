namespace CompanyScorecard.Domain.Enums;

/// <summary>Computed, never typed (requirement 13). Serialized as ACTIVE, COMPLETED; the UI says AKTİF / TAMAMLANDI.</summary>
public enum JobStatus
{
    Active = 1,
    Completed = 2,
}
