namespace CompanyScorecard.Application.Features.Auth.Constants;

public static class AuthMessages
{
    /// <summary>One message for every sign-in failure: it never says which part was wrong (spec 0005, requirement 2).</summary>
    public const string InvalidCredentials = "E-posta veya şifre hatalı.";

    /// <summary>The address key is locked (spec 0017, requirement 9): the same text for every address, nothing about attempts or time left.</summary>
    public const string SignInLocked =
        "Çok fazla hatalı deneme. Bu e-posta adresiyle giriş 15 dakika kapalı; sonra yeniden dene. Şifreni hatırlamıyorsan kurum sahibine başvur.";

    /// <summary>A password change while the address key is locked (spec 0017, requirement 4); the session stays open.</summary>
    public const string ChangeLocked =
        "Çok fazla hatalı deneme. Şifre değişikliği ve bu e-posta adresiyle giriş 15 dakika kapalı. Bu oturum açık kalır; 15 dakika sonra yeniden dene.";

    // Spec 0017, requirement 3: the password rules, client and server alike.
    public const string CurrentPasswordRequired = "Mevcut şifreni yaz.";
    public const string PasswordTooShort = "Şifre en az 10 karakter olmalı.";
    public const string PasswordTooLong = "Şifre en çok 128 karakter olabilir.";
    public const string PasswordSameAsCurrent = "Yeni şifre mevcut şifreyle aynı olamaz.";
    public const string PasswordRepeatDiffers = "Şifreler aynı değil.";

    /// <summary>Spec 0017, requirement 4 (Hesabım).</summary>
    public const string CurrentPasswordWrong = "Mevcut şifre hatalı.";

    /// <summary>Spec 0017, requirement 6 (Şifreni belirle).</summary>
    public const string InitialPasswordWrong = "Kurum sahibinin verdiği şifre hatalı.";

    public const int PasswordMinLength = 10;
    public const int PasswordMaxLength = 128;

    /// <summary>
    /// The longest password a sign-in or a change verifies (review R-3): longer input is refused before any hashing — sign-in by its
    /// validator, the change as a wrong current password that is not counted.
    /// </summary>
    public const int SubmittedPasswordMaxLength = 200;
}
