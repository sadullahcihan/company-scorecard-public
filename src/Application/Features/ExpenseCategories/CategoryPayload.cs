using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CompanyScorecard.Application.Features.ExpenseCategories;

/// <summary>
/// The <c>EventLog.Payload</c> of a category entry: <c>{"old":{"name":…}|null,"new":{"name":…}|null,"pastPeriodEdit":false}</c>,
/// the same shape as the expense entries (an add has no old, a delete no new).
/// </summary>
public static class CategoryPayload
{
    public static string Build(string? oldName, string? newName)
    {
        using var stream = new MemoryStream();
        var options = new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var writer = new Utf8JsonWriter(stream, options))
        {
            writer.WriteStartObject();
            Write(writer, "old", oldName);
            Write(writer, "new", newName);
            writer.WriteBoolean("pastPeriodEdit", false);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Write(Utf8JsonWriter writer, string property, string? name)
    {
        if (name is null)
        {
            writer.WriteNull(property);
            return;
        }

        writer.WriteStartObject(property);
        writer.WriteString("name", name);
        writer.WriteEndObject();
    }
}
