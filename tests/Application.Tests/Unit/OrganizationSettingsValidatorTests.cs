using CompanyScorecard.Application.Features.Organizations.Commands.UpdateOrganizationSettings;
using CompanyScorecard.Application.Features.Organizations.Constants;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class OrganizationSettingsValidatorTests
{
    private static UpdateOrganizationSettingsCommand Command(string? name = "Boreas", int? month = 1, uint? version = 7u) => new(name, month, version);

    private static readonly UpdateOrganizationSettingsCommandValidator _validator = new();

    [Theory]
    [InlineData("A")]
    [InlineData("Boreas Mühendislik A.Ş.")]
    [InlineData("  Boşluklu  ")]
    public void AC2_Name_Accepted(string name) => _validator.Validate(Command(name)).IsValid.ShouldBeTrue();

    [Fact]
    public void AC2_Name_100Characters_Accepted_101Refused()
    {
        _validator.Validate(Command(new string('a', 100))).IsValid.ShouldBeTrue();

        var result = _validator.Validate(Command(new string('a', 101)));
        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(OrganizationsMessages.NameTooLong);
        result.Errors[0].PropertyName.ShouldBe(nameof(UpdateOrganizationSettingsCommand.Name));
    }

    [Fact]
    public void AC2_Name_LengthIsCountedAfterTrimming() =>
        _validator.Validate(Command("  " + new string('a', 100) + "  ")).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t \n")]
    public void AC2_Name_EmptyOrWhitespace_Refused(string? name)
    {
        var result = _validator.Validate(Command(name));

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(OrganizationsMessages.NameRequired);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(12)]
    public void AC3_Month_OneToTwelve_Accepted(int month) => _validator.Validate(Command(month: month)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void AC3_Month_Outside_Refused(int? month)
    {
        var result = _validator.Validate(Command(month: month));

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(OrganizationsMessages.FiscalYearStartMonthInvalid);
        result.Errors[0].PropertyName.ShouldBe(nameof(UpdateOrganizationSettingsCommand.FiscalYearStartMonth));
    }

    [Fact]
    public void AC5_MissingVersion_Refused()
    {
        var result = _validator.Validate(Command(version: null));

        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(OrganizationsMessages.VersionRequired);
        result.Errors[0].PropertyName.ShouldBe(nameof(UpdateOrganizationSettingsCommand.Version));
    }
}
