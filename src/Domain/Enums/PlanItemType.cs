namespace CompanyScorecard.Domain.Enums;

/// <summary>Taksit or hakediş (spec 0009, requirement 3). Serialized as INSTALLMENT, PROGRESS_PAYMENT.</summary>
public enum PlanItemType
{
    Installment = 1,
    ProgressPayment = 2,
}
