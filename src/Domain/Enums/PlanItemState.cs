namespace CompanyScorecard.Domain.Enums;

/// <summary>Derived from the item's active invoice and collections (requirement 5). Serialized as PLANNED, INVOICED, PARTIALLY_COLLECTED, COLLECTED.</summary>
public enum PlanItemState
{
    Planned = 1,
    Invoiced = 2,
    PartiallyCollected = 3,
    Collected = 4,
}
