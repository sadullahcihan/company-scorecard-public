using CompanyScorecard.Application.Features.Auth.Commands.ChangeOwnPassword;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0017, requirement 3 and AC-2: the password rules with their boundaries; the same validator guards the server.</summary>
[Trait("Category", "Unit")]
public class ChangeOwnPasswordValidatorTests
{
    private const string Current = "eski-sifre-2026";
    private static readonly ChangeOwnPasswordCommandValidator _validator = new();

    private static ChangeOwnPasswordCommand Command(string? current = Current, string? next = "yeni bir cümle şifre", string? repeat = null) =>
        new(current, next, repeat ?? next);

    private static string[] Messages(ChangeOwnPasswordCommand command, string property) =>
        _validator.Validate(command).Errors.Where(e => e.PropertyName == property).Select(e => e.ErrorMessage).ToArray();

    [Fact]
    public void AC2_ValidCommand_Passes() => _validator.Validate(Command()).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AC2_EmptyCurrent_MevcutSifreniYaz(string? current) =>
        Messages(Command(current: current), nameof(ChangeOwnPasswordCommand.CurrentPassword)).ShouldBe(["Mevcut şifreni yaz."]);

    [Fact]
    public void AC2_NewLength_9Refused_10And128Accepted_129Refused()
    {
        Messages(Command(next: new string('a', 9)), nameof(ChangeOwnPasswordCommand.NewPassword)).ShouldBe(["Şifre en az 10 karakter olmalı."]);
        _validator.Validate(Command(next: new string('a', 10))).IsValid.ShouldBeTrue();
        _validator.Validate(Command(next: new string('a', 128))).IsValid.ShouldBeTrue();
        Messages(Command(next: new string('a', 129)), nameof(ChangeOwnPasswordCommand.NewPassword)).ShouldBe(["Şifre en çok 128 karakter olabilir."]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AC2_EmptyNew_TooShort(string? next) =>
        Messages(Command(next: next, repeat: next ?? string.Empty), nameof(ChangeOwnPasswordCommand.NewPassword)).ShouldBe(["Şifre en az 10 karakter olmalı."]);

    [Fact]
    public void AC2_SpacesAreNotTrimmed_TheyCountAndMakeItDifferent()
    {
        // 8 visible characters plus a leading and a trailing space: 10 characters, accepted as typed.
        _validator.Validate(Command(next: " abcdefgh ")).IsValid.ShouldBeTrue();

        // The current password with spaces around it is a different password.
        _validator.Validate(Command(next: " " + Current + " ")).IsValid.ShouldBeTrue();

        // The repeat must match exactly, spaces included.
        Messages(Command(next: " abcdefgh ", repeat: "abcdefgh"), nameof(ChangeOwnPasswordCommand.NewPasswordRepeat)).ShouldBe(["Şifreler aynı değil."]);
    }

    [Fact]
    public void AC2_RepeatDiffers_SifrelerAyniDegil() =>
        Messages(Command(next: "yeni bir cümle şifre", repeat: "yeni bir cümle sifre"), nameof(ChangeOwnPasswordCommand.NewPasswordRepeat)).ShouldBe(["Şifreler aynı değil."]);

    [Fact]
    public void AC2_NewEqualsCurrent_Refused() =>
        Messages(Command(next: Current), nameof(ChangeOwnPasswordCommand.NewPassword)).ShouldBe(["Yeni şifre mevcut şifreyle aynı olamaz."]);

    [Fact]
    public void AC2_NoCompositionRule()
    {
        _validator.Validate(Command(next: "aaaaaaaaaa")).IsValid.ShouldBeTrue();
        _validator.Validate(Command(next: "1234567890")).IsValid.ShouldBeTrue();
    }
}
