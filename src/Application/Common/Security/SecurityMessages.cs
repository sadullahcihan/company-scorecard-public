namespace CompanyScorecard.Application.Common.Security;

/// <summary>User-facing texts (Turkish UI language, docs/conventions.md).</summary>
public static class SecurityMessages
{
    public const string NotAuthorized = "Bu işlem için yetkiniz yok.";
    public const string SessionEnded = "Oturumunuz sona erdi. Lütfen yeniden giriş yapın.";

    /// <summary>A restricted session asked for anything but its identity or the password change (spec 0017, requirement 6).</summary>
    public const string PasswordChangeRequired = "Devam etmek için kurum sahibinin verdiği şifreyi kendi şifrenle değiştir.";
}
