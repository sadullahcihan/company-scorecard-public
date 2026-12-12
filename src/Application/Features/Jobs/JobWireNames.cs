using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Jobs;

/// <summary>
/// Parses the API's names of the job enums (<c>INSTALLMENT</c>, <c>PROGRESS_PAYMENT</c>). The commands carry them as text so
/// the HTTP endpoints stay free of Domain types (forbidden dependency 4); a number or any other text is not a name.
/// </summary>
public static class JobWireNames
{
    public static bool TryParsePlanItemType(string? value, out PlanItemType type)
    {
        foreach (var candidate in Enum.GetValues<PlanItemType>())
        {
            var wire = System.Text.Json.JsonNamingPolicy.SnakeCaseUpper.ConvertName(candidate.ToString());
            if (string.Equals(wire, value, StringComparison.OrdinalIgnoreCase))
            {
                type = candidate;
                return true;
            }
        }

        type = default;
        return false;
    }
}
