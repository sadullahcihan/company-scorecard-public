namespace CompanyScorecard.Application.Features.Quotes.Constants;

/// <summary>User-facing texts (Turkish UI language, docs/conventions.md).</summary>
public static class QuotesMessages
{
    /// <summary>Also the answer for another organization's quote: it behaves as if it does not exist.</summary>
    public const string QuoteNotFound = "Teklif bulunamadı.";

    public const string ConcurrencyConflict = "Teklif bu arada değişti. Yenileyip yeniden deneyin.";

    public const string ClosedQuoteIsImmutable = "Kapanmış teklif değiştirilemez.";
    public const string OnlyDraftCanBeEdited = "Yalnızca taslak teklif düzenlenebilir; gönderilmiş teklifte değişiklik revizyonla yapılır.";
    public const string OnlyDraftCanBeSent = "Yalnızca taslak teklif gönderilebilir.";
    public const string OnlySentCanBeRevised = "Revizyon yalnızca gönderilmiş teklife eklenir; taslak doğrudan düzenlenir.";
    public const string OnlySentCanBeWonOrLost = "Yalnızca gönderilmiş teklif kazanıldı veya kaybedildi olarak kapatılabilir.";

    public const string CustomerRequired = "Müşteri seçilmeli.";
    public const string TitleRequired = "Başlık gerekli.";
    public const string TitleTooLong = "Başlık en fazla 200 karakter olabilir.";
    public const string AmountInvalid = "Tutar geçerli bir sayı olmalı.";
    public const string AmountMustBePositive = "Tutar sıfırdan büyük olmalı.";
    public const string AmountTooLarge = "Tutar en fazla 999.999.999,99 olabilir.";
    public const string AmountTooManyDecimals = "Tutar en fazla iki ondalık basamak içerebilir.";
    public const string ValidUntilRequired = "Geçerlilik tarihi gerekli.";
    public const string ValidUntilInPast = "Geçerlilik tarihi bugünden önce olamaz.";
    public const string ScopeNoteTooLong = "Kapsam notu en fazla 2000 karakter olabilir.";
    public const string ChangeNoteRequired = "Değişiklik notu gerekli.";
    public const string ChangeNoteTooLong = "Değişiklik notu en fazla 1000 karakter olabilir.";
    public const string VersionRequired = "Sürüm bilgisi gerekli.";
    public const string OutcomeInvalid = "Sonuç geçersiz.";
    public const string LostReasonRequired = "Kaybedilen teklif için neden seçilmeli.";
    public const string LostReasonInvalid = "Kayıp nedeni geçersiz.";
    public const string LostNoteTooLong = "Kayıp notu en fazla 500 karakter olabilir.";
    public const string StatusFilterInvalid = "Durum süzgeci open, closed veya all olmalı.";
    public const string SearchTooLong = "Arama metni en fazla 200 karakter olabilir.";
    public const string PageIndexInvalid = "Sayfa numarası 0 ile 100000 arasında olmalı.";
}
