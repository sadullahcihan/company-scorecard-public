using CompanyScorecard.Domain.Common;

namespace CompanyScorecard.Domain.Entities;

/// <summary>The tenant itself. Not tenant-owned: users reach only their own organization by id from the token.</summary>
public class Organization : Entity
{
    public const string DefaultCurrency = "TRY";
    public const string DefaultTimeZone = "Europe/Istanbul";

    public string Name { get; set; } = string.Empty;

    /// <summary>ISO 4217 code.</summary>
    public string Currency { get; set; } = DefaultCurrency;

    /// <summary>IANA time zone id; "today" is computed in it.</summary>
    public string TimeZone { get; set; } = DefaultTimeZone;

    /// <summary>The month (1 = Ocak … 12 = Aralık) the fiscal year starts; stored only — every figure stays calendar-year based until Hedefler (spec 0011).</summary>
    public int FiscalYearStartMonth { get; set; } = 1;

    /// <summary>Optimistic-concurrency token (PostgreSQL <c>xmin</c>); a profile save carries the version it read.</summary>
    public uint Version { get; set; }
}
