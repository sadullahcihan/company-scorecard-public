namespace CompanyScorecard.Application.Features.Customers.Constants;

public static class CustomersMessages
{
    /// <summary>Also the answer for another organization's customer: it behaves as if it does not exist.</summary>
    public const string CustomerNotFound = "Müşteri bulunamadı.";

    public const string PageIndexTooLarge = "Sayfa numarası en fazla 100000 olabilir.";

    public const string TitleAlreadyExists = "Bu adla kayıtlı bir müşteri zaten var.";

    public const string CustomerHasQuotes = "Teklifi olan müşteri silinemez.";

    public const string TagsInvalid = "En fazla 10 etiket girilebilir; her etiket en fazla 40 karakter olabilir.";
}
