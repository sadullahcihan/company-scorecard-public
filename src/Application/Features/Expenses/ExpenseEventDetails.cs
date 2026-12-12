using System.Globalization;
using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>The short <c>Detail</c> text of expense entries: <c>key=value; …</c>, ASCII keys, no supplier or note (no free text, never personal data).</summary>
public static class ExpenseEventDetails
{
    public static string Of(ExpenseSnapshot snapshot) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"date={snapshot.ExpenseDate:yyyy-MM-dd}; amount={snapshot.Amount:0.00}; status={ExpenseWireNames.ToWire(snapshot.PaymentStatus)}");

    public static string Of(Expense expense) => Of(ExpenseSnapshot.Of(expense));
}
