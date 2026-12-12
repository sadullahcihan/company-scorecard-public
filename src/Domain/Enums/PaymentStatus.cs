namespace CompanyScorecard.Domain.Enums;

/// <summary>Payment state of an expense (spec 0010). Serialized by the API as PAID and TO_PAY; overdue is computed, never stored.</summary>
public enum PaymentStatus
{
    Paid = 1,
    ToPay = 2,
}
