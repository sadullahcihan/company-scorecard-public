using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Quotes;

/// <summary>The short context text of a quote's event log entries — one definition for the handlers and the demo-data seeder.</summary>
public static class QuoteEventDetails
{
    public static string Created(string number) => number;

    public static string Sent(string number) => number;

    public static string Revised(string number, int revision) => $"{number} R{revision}";

    public static string Won(string number) => number;

    public static string Lost(string number, LostReason reason) => $"{number} {reason.ToString().ToUpperInvariant()}";

    public static string Abandoned(string number) => number;
}
