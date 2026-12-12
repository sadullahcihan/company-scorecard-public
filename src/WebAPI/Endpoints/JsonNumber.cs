using System.Text.Json;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>
/// Reads a money amount from a request body without failing the whole request on a bad value: a
/// missing, string, boolean or null amount becomes null, so the validator answers with a message on the
/// <c>Amount</c> field (AC-2) instead of a plain 400. A number too large for <see cref="decimal"/> becomes
/// <see cref="decimal.MaxValue"/>, which the validator reports as over the maximum.
/// </summary>
public static class JsonNumber
{
    public static decimal? ToDecimal(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return element.TryGetDecimal(out var value) ? value : decimal.MaxValue;
    }

    /// <summary>
    /// A whole number from a request body: a missing, string, boolean, null, fractional or out-of-range value becomes null, so
    /// the validator answers on the field (spec 0011, AC-3) instead of a plain 400.
    /// </summary>
    public static int? ToInt32(JsonElement element) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value) ? value : null;
}
