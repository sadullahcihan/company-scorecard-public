using System.Globalization;

namespace CompanyScorecard.Application.Features.Jobs;

/// <summary>
/// The short context text of a job's event log entries (≤ 500 characters, no personal data): <c>key=value; key=value</c>
/// with amounts in invariant format. One definition for the handlers and the migration's backfill text.
/// </summary>
public static class JobEventDetails
{
    public static string Created(string jobNumber, string quoteNumber, decimal contractAmount) =>
        $"job={jobNumber}; quote={quoteNumber}; amount={Amount(contractAmount)}";

    public static string PlanSaved(string jobNumber, int itemCount, decimal planAmount) =>
        $"job={jobNumber}; items={itemCount.ToString(CultureInfo.InvariantCulture)}; amount={Amount(planAmount)}";

    public static string InvoiceRecorded(string jobNumber, string itemName, string invoiceNumber, decimal amount) =>
        $"job={jobNumber}; item={itemName}; invoice={invoiceNumber}; amount={Amount(amount)}";

    public static string CollectionRecorded(string jobNumber, string itemName, string invoiceNumber, decimal amount, DateOnly date) =>
        $"{InvoiceRecorded(jobNumber, itemName, invoiceNumber, amount)}; date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    /// <summary>An invoice or a collection cancelled: what it was and why (the reason is at most 200 characters).</summary>
    public static string Cancelled(string jobNumber, string itemName, string invoiceNumber, decimal amount, string reason) =>
        $"{InvoiceRecorded(jobNumber, itemName, invoiceNumber, amount)}; reason={reason}";

    public static string PaymentTermChanged(string jobNumber, int days) =>
        $"job={jobNumber}; days={days.ToString(CultureInfo.InvariantCulture)}";

    public static string Amount(decimal amount) => amount.ToString("F2", CultureInfo.InvariantCulture);
}
