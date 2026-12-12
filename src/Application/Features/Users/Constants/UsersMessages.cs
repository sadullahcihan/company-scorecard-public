namespace CompanyScorecard.Application.Features.Users.Constants;

/// <summary>User-facing texts (Turkish UI language, docs/conventions.md). Texts come from the approved mockup tabs 3-16 (spec 0012).</summary>
public static class UsersMessages
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 320;
    public const int PasswordMinLength = 10;
    public const int PasswordMaxLength = 128;

    public const string ConcurrencyConflict = "Kullanıcı bu arada değişti.";

    public const string NameRequired = "Ad soyad boş olamaz.";
    public const string NameTooLong = "Ad soyad en çok 100 karakter olabilir.";
    public const string EmailInvalid = "Geçerli bir e-posta adresi yaz.";
    public const string EmailTooLong = "E-posta en çok 320 karakter olabilir.";
    public const string EmailInUse = "Bu e-posta adresi zaten kullanılıyor.";
    public const string RoleRequired = "Bir rol seç.";
    public const string PasswordTooShort = "Şifre en az 10 karakter olmalı.";
    public const string PasswordTooLong = "Şifre en çok 128 karakter olabilir.";
    public const string VersionRequired = "Sürüm bilgisi gerekli.";

    public const string UserNotFound = "Kullanıcı bulunamadı.";
    public const string DeactivatedRole = "Pasif kullanıcının rolü değiştirilemez.";
    public const string PasswordNotResettable = "Bu kullanıcının şifresi sıfırlanamaz.";
    public const string LastOwner = "Kurumda en az bir etkin kurum sahibi kalmalı.";
}
