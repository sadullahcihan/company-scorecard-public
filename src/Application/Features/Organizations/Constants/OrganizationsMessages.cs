namespace CompanyScorecard.Application.Features.Organizations.Constants;

/// <summary>User-facing texts (Turkish UI language, docs/conventions.md).</summary>
public static class OrganizationsMessages
{
    public const int NameMaxLength = 100;

    public const string ConcurrencyConflict = "Kurum bilgileri bu arada değişti.";

    public const string NameRequired = "Kurum adı boş olamaz.";
    public const string NameTooLong = "Kurum adı en çok 100 karakter olabilir.";
    public const string FiscalYearStartMonthInvalid = "Mali yıl başlangıcı Ocak–Aralık arasında bir ay olmalı.";
    public const string VersionRequired = "Sürüm bilgisi gerekli.";

    /// <summary>Also the answer if the token's organization row is gone (a session that should have ended).</summary>
    public const string OrganizationNotFound = "Kurum bulunamadı.";
}
