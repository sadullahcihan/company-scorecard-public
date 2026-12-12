using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>The API's names for <see cref="PaymentStatus"/> (<c>PAID</c>, <c>TO_PAY</c>); a number or any other text is not a name.</summary>
public static class ExpenseWireNames
{
    public const string Paid = "PAID";
    public const string ToPay = "TO_PAY";

    public static string ToWire(PaymentStatus status) => status switch
    {
        PaymentStatus.Paid => Paid,
        PaymentStatus.ToPay => ToPay,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown payment status."),
    };

    public static bool TryParsePaymentStatus(string? value, out PaymentStatus status)
    {
        switch (value)
        {
            case Paid:
                status = PaymentStatus.Paid;
                return true;
            case ToPay:
                status = PaymentStatus.ToPay;
                return true;
            default:
                status = default;
                return false;
        }
    }
}
