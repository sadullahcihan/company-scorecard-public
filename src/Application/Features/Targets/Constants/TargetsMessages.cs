namespace CompanyScorecard.Application.Features.Targets.Constants;

/// <summary>User-facing texts (Turkish UI language, docs/conventions.md).</summary>
public static class TargetsMessages
{
    public const long MaxAmount = 999_999_999;

    public const string ConcurrencyConflict = "Hedefler bu arada değişti.";

    public const string YearInvalid = "Yıl geçerli bir takvim yılı olmalı (önceki, bu veya sonraki yıl).";
    public const string MonthsInvalid = "Oniki ayın hepsi gönderilmeli.";
    public const string AmountFraction = "Kuruş girilmez; tam lira yaz.";
    public const string AmountNegative = "Tutar 0 veya daha büyük olmalı.";
    public const string AmountTooLarge = "Tutar en çok 999.999.999 olabilir.";
    public const string AmountInvalid = "Geçerli bir tutar yaz.";
}
