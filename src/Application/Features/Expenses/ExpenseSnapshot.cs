using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>
/// The audited values of an expense at one moment (spec 0010, requirement 10): what an event log entry keeps as
/// "old" and "new". A plain value, so it can be taken before and after an edit and survives a delete.
/// </summary>
public sealed record ExpenseSnapshot(
    DateOnly ExpenseDate,
    decimal Amount,
    Guid CategoryId,
    string? Supplier,
    string? Note,
    Guid? JobId,
    PaymentStatus PaymentStatus,
    DateOnly? PaidOn,
    DateOnly? DueOn)
{
    /// <summary>The audited values of <paramref name="expense"/> as they are now.</summary>
    public static ExpenseSnapshot Of(Expense expense) =>
        new(expense.ExpenseDate, expense.Amount, expense.CategoryId, expense.Supplier, expense.Note, expense.JobId, expense.PaymentStatus, expense.PaidOn, expense.DueOn);
}

/// <summary>
/// Builds the <c>EventLog.Payload</c> JSON: <c>{"old":…|null,"new":…|null,"pastPeriodEdit":bool}</c> (plan 0010,
/// Risks: edit in place, audit). Amounts are written as JSON numbers with their scale kept (<c>148250.50</c>), dates as
/// <c>YYYY-MM-DD</c>, the status by its API name; property names are camelCase. Deterministic: same input, same text.
/// </summary>
public static class ExpensePayload
{
    public static string Build(ExpenseSnapshot? oldValues, ExpenseSnapshot? newValues, bool pastPeriodEdit)
    {
        using var stream = new MemoryStream();
        var options = new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var writer = new Utf8JsonWriter(stream, options))
        {
            writer.WriteStartObject();
            Write(writer, "old", oldValues);
            Write(writer, "new", newValues);
            writer.WriteBoolean("pastPeriodEdit", pastPeriodEdit);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Write(Utf8JsonWriter writer, string name, ExpenseSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            writer.WriteNull(name);
            return;
        }

        writer.WriteStartObject(name);
        writer.WriteString("expenseDate", Date(snapshot.ExpenseDate));
        writer.WriteNumber("amount", snapshot.Amount);
        writer.WriteString("categoryId", snapshot.CategoryId);
        WriteText(writer, "supplier", snapshot.Supplier);
        WriteText(writer, "note", snapshot.Note);
        if (snapshot.JobId is { } jobId)
        {
            writer.WriteString("jobId", jobId);
        }
        else
        {
            writer.WriteNull("jobId");
        }

        writer.WriteString("paymentStatus", ExpenseWireNames.ToWire(snapshot.PaymentStatus));
        WriteText(writer, "paidOn", snapshot.PaidOn is { } paid ? Date(paid) : null);
        WriteText(writer, "dueOn", snapshot.DueOn is { } due ? Date(due) : null);
        writer.WriteEndObject();
    }

    private static void WriteText(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
