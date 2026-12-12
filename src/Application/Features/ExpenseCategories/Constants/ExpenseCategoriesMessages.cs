namespace CompanyScorecard.Application.Features.ExpenseCategories.Constants;

/// <summary>User-facing texts of the expense categories (Turkish UI language, docs/conventions.md).</summary>
public static class ExpenseCategoriesMessages
{
    /// <summary>Also the answer for another organization's category: it behaves as if it does not exist.</summary>
    public const string CategoryNotFound = "Kategori bulunamadı.";

    public const string ConcurrencyConflict = "Kategori bu arada değişti. Yenileyip yeniden deneyin.";
    public const string CategoryInUse = "Bu kategori giderlerde kullanıldığı için silinemez.";
    public const string NameRequired = "Kategori adı gerekli.";
    public const string NameTooLong = "Kategori adı en fazla 40 karakter olabilir.";
    public const string NameAlreadyExists = "Bu adda bir kategori var.";
    public const string VersionRequired = "Sürüm bilgisi gerekli.";
}
