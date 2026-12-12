namespace CompanyScorecard.Application.Features.Expenses.Constants;

/// <summary>User-facing texts of the expense feature (Turkish UI language, docs/conventions.md).</summary>
public static class ExpensesMessages
{
    public const string ExpenseDateRequired = "Gider tarihi gerekli.";
    public const string ExpenseDateInFuture = "Gider tarihi bugünden sonra olamaz.";
    public const string ExpenseDateTooOld = "Gider tarihi 01.01.2020'den önce olamaz.";
    public const string AmountInvalid = "Tutar geçerli bir sayı olmalı.";
    public const string AmountMustBePositive = "Tutar sıfırdan büyük olmalı.";
    public const string AmountTooLarge = "Tutar en fazla 999.999.999,99 olabilir.";
    public const string AmountTooManyDecimals = "Tutar en fazla iki ondalık basamak içerebilir.";
    public const string CategoryRequired = "Kategori seç.";
    public const string SupplierTooLong = "Tedarikçi en fazla 120 karakter olabilir.";
    public const string NoteTooLong = "Not en fazla 500 karakter olabilir.";
    public const string PaymentStatusInvalid = "Ödeme durumu Ödendi veya Ödenecek olmalı.";
    public const string PaidOnRequired = "Ödeme tarihi zorunlu.";
    public const string PaidOnInFuture = "Ödeme tarihi bugünden sonra olamaz.";
    public const string DueOnRequired = "Vade tarihi zorunlu.";
    public const string DueOnBeforeExpenseDate = "Vade tarihi gider tarihinden önce olamaz.";

    /// <summary>Also the answer for another organization's expense, and for Sales an expense outside its jobs: it behaves as if it does not exist.</summary>
    public const string ExpenseNotFound = "Gider bulunamadı.";

    public const string JobNotFound = "İş bulunamadı.";
    public const string CategoryNotFound = "Kategori bulunamadı.";
    public const string ConcurrencyConflict = "Gider bu arada değişti. Yenileyip yeniden deneyin.";
    public const string VersionRequired = "Sürüm bilgisi gerekli.";
    public const string PeriodInvalid = "Dönem month, quarter, year veya all olmalı.";
    public const string PaymentFilterInvalid = "Ödeme süzgeci all, paid, toPay veya overdue olmalı.";
    public const string JobFilterInvalid = "İş süzgeci geçerli bir iş kimliği veya general olmalı.";
    public const string SearchTooLong = "Arama metni en fazla 200 karakter olabilir.";
    public const string PageIndexInvalid = "Sayfa numarası 0 ile 100000 arasında olmalı.";
    public const string AlreadyPaid = "Gider zaten ödenmiş.";
}
