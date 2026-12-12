using CompanyScorecard.Application.Features.Users.Commands.ResetUserPassword;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>Spec 0019, requirement 3 and AC-4: 10 to 128 characters, not trimmed, no other rule.</summary>
[Trait("Category", "Unit")]
public class ResetUserPasswordValidatorTests
{
    private readonly ResetUserPasswordCommandValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123456789")]
    public void AC4_TooShort_Refused(string? password) => ErrorsOf(password).ShouldBe(["Şifre en az 10 karakter olmalı."]);

    [Fact]
    public void AC4_129_Refused() => ErrorsOf(new string('a', 129)).ShouldBe(["Şifre en çok 128 karakter olabilir."]);

    [Theory]
    [InlineData(10)]
    [InlineData(128)]
    public void AC4_10And128_Accepted(int length) => ErrorsOf(new string('a', length)).ShouldBeEmpty();

    [Fact]
    public void AC4_SpacesKept_NotTrimmed()
    {
        ErrorsOf("  abcdef  ").ShouldBeEmpty();
        ErrorsOf(new string(' ', 10)).ShouldBeEmpty();
    }

    [Fact]
    public void VersionRequired() =>
        _validator.Validate(new ResetUserPasswordCommand(Guid.NewGuid(), null, "abcdefghij")).Errors.Select(e => e.ErrorMessage).ShouldBe(["Sürüm bilgisi gerekli."]);

    [Fact]
    public void ToString_HidesThePassword() =>
        new ResetUserPasswordCommand(Guid.NewGuid(), 1, "gizli-sifre-123").ToString().ShouldNotContain("gizli");

    private List<string> ErrorsOf(string? password) =>
        _validator.Validate(new ResetUserPasswordCommand(Guid.NewGuid(), 1, password)).Errors.Select(e => e.ErrorMessage).ToList();
}
