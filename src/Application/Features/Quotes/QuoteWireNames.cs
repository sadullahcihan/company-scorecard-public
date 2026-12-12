using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Quotes;

/// <summary>
/// Parses the API's names for the closing enums (<c>WON</c>, <c>PRICE</c>, ...). The close command carries them
/// as text so the HTTP endpoints stay free of Domain types (forbidden dependency 4); a number or any
/// other text is not a name.
/// </summary>
public static class QuoteWireNames
{
    public static bool TryParseOutcome(string? value, out CloseOutcome outcome) => TryParse(value, out outcome);

    public static bool TryParseLostReason(string? value, out LostReason reason) => TryParse(value, out reason);

    private static bool TryParse<T>(string? value, out T result)
        where T : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<T>())
        {
            if (string.Equals(candidate.ToString(), value, StringComparison.OrdinalIgnoreCase))
            {
                result = candidate;
                return true;
            }
        }

        result = default;
        return false;
    }
}
