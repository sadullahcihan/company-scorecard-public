namespace CompanyScorecard.Application.Features.Jobs.Constants;

/// <summary>User-facing texts (Turkish UI language, docs/conventions.md).</summary>
public static class JobsMessages
{
    /// <summary>Also the answer for another organization's job, and a colleague's job for Sales: it behaves as if it does not exist.</summary>
    public const string JobNotFound = "İş bulunamadı.";

    public const string ConcurrencyConflict = "İş bu arada değişti. Yenileyip yeniden deneyin.";

    public const string StatusFilterInvalid = "Durum süzgeci open, closed veya all olmalı.";
    public const string CollectionFilterInvalid = "Tahsilat süzgeci all veya overdue olmalı.";
    public const string SearchTooLong = "Arama metni en fazla 200 karakter olabilir.";
    public const string PageIndexInvalid = "Sayfa numarası 0 ile 100000 arasında olmalı.";

    public const string VersionRequired = "Sürüm bilgisi gerekli.";
    public const string ItemsRequired = "Plan kalemleri gerekli.";
    public const string TooManyItems = "Planda en fazla 60 kalem olabilir.";
    public const string ItemNameRequired = "Kalem adı gerekli.";
    public const string ItemNameTooLong = "Kalem adı en fazla 100 karakter olabilir.";
    public const string ItemTypeInvalid = "Kalem türü Taksit veya Hakediş olmalı.";
    public const string ItemDateRequired = "Beklenen tarih gerekli.";
    public const string AmountInvalid = "Tutar geçerli bir sayı olmalı.";
    public const string AmountMustBePositive = "Tutar sıfırdan büyük olmalı.";
    public const string AmountTooLarge = "Tutar en fazla 999.999.999,99 olabilir.";
    public const string AmountTooManyDecimals = "Tutar en fazla iki ondalık basamak içerebilir.";

    public const string PlanItemNotFound = "Plan kalemi bulunamadı.";
    public const string PlanItemIdsMustBeDistinct = "Aynı plan kalemi bir kez gönderilebilir.";
    public static string ItemWithInvoiceCannotBeRemoved(string name) => $"“{name}” kaleminin faturası var (iptal edilmiş olsa da); plandan çıkarılamaz.";
    public static string InvoicedItemAmountCannotChange(string name) => $"“{name}” kaleminin geçerli bir faturası var; tutarı değiştirilemez. Önce faturayı iptal edin.";

    /// <summary>The plan's sum differs from the contract: names the amount and the direction (requirement 4).</summary>
    public static string PlanDifference(decimal difference) =>
        difference > 0m
            ? $"Plan toplamı sözleşme tutarından {Money(difference)} eksik; kaydedilemez."
            : $"Plan toplamı sözleşme tutarından {Money(-difference)} fazla; kaydedilemez.";

    public const string InvoiceNumberAlreadyUsed = "Bu fatura numarası kullanılmış.";
    public const string InvoiceNumberRequired = "Fatura numarası gerekli.";
    public const string InvoiceNumberTooLong = "Fatura numarası en fazla 40 karakter olabilir.";
    public const string InvoiceDateRequired = "Fatura tarihi gerekli.";
    public const string InvoiceDateInFuture = "Fatura tarihi bugünden sonra olamaz.";
    public static string InvoiceAmountMustEqualItem(decimal amount) => $"Fatura tutarı plan kaleminin tutarına ({Money(amount)}) eşit olmalı.";
    public static string ItemAlreadyInvoiced(string name) => $"“{name}” kaleminin geçerli bir faturası var.";

    public const string InvoiceNotFound = "Fatura bulunamadı.";
    public const string CollectionNotFound = "Tahsilat bulunamadı.";
    public const string CollectionOnCancelledInvoice = "İptal edilmiş faturaya tahsilat eklenemez.";
    public const string CollectionDateRequired = "Tahsilat tarihi gerekli.";
    public const string CollectionDateBeforeInvoice = "Tahsilat tarihi fatura tarihinden önce olamaz.";
    public const string CollectionDateInFuture = "Tahsilat tarihi bugünden sonra olamaz.";
    public const string NoteTooLong = "Not en fazla 200 karakter olabilir.";

    /// <summary>Overpayment (requirement 7): names the remaining amount.</summary>
    public static string Overpayment(decimal remaining) => $"Tahsilat tutarı kalan tutarı ({Money(remaining)}) aşıyor.";

    public const string ReasonRequired = "İptal gerekçesi gerekli.";
    public const string ReasonTooLong = "İptal gerekçesi en fazla 200 karakter olabilir.";
    public const string InvoiceAlreadyCancelled = "Bu fatura zaten iptal edilmiş.";
    public const string CollectionAlreadyCancelled = "Bu tahsilat zaten iptal edilmiş.";
    public const string InvoiceHasActiveCollection = "Faturanın geçerli tahsilatı var; önce tahsilatları iptal edin.";

    public const string TermInvalid = "Vade günü 0 ile 365 arasında olmalı.";

    /// <summary>"₺40.000,00" — tr-TR, explicit culture (T-4).</summary>
    public static string Money(decimal amount) =>
        "₺" + amount.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
}
