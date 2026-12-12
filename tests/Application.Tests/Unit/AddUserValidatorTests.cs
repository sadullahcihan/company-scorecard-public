using CompanyScorecard.Application.Features.Users.Commands.AddUser;
using CompanyScorecard.Application.Features.Users.Constants;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-3 — the field rules of adding a user, with their boundaries; the same validator guards the server.</summary>
[Trait("Category", "Unit")]
public class AddUserValidatorTests
{
    private static readonly AddUserCommandValidator _validator = new();

    private static AddUserCommand Command(string? name = "Mert Kaya", string? email = "mert@boreas.example", string? role = "Sales", string? password = "0123456789") =>
        new(name, email, role, password);

    private static string Message(AddUserCommand command, string property)
    {
        var result = _validator.Validate(command);
        return result.Errors.Where(e => e.PropertyName == property).Select(e => e.ErrorMessage).ShouldHaveSingleItem();
    }

    [Fact]
    public void AC3_ValidCommand_Passes() => _validator.Validate(Command()).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AC3_Name_EmptyOrWhitespace_Refused(string? name) =>
        Message(Command(name: name), nameof(AddUserCommand.FullName)).ShouldBe(UsersMessages.NameRequired);

    [Fact]
    public void AC3_Name_100Accepted_101Refused_CountedAfterTrimming_InnerSpacesKept()
    {
        _validator.Validate(Command(name: new string('a', 100))).IsValid.ShouldBeTrue();
        _validator.Validate(Command(name: "  " + new string('a', 100) + "  ")).IsValid.ShouldBeTrue();
        _validator.Validate(Command(name: "Mert  Kaya")).IsValid.ShouldBeTrue();
        Message(Command(name: new string('a', 101)), nameof(AddUserCommand.FullName)).ShouldBe(UsersMessages.NameTooLong);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mert.example.com")]
    [InlineData("mert@@example.com")]
    [InlineData("mert@ex@ample.com")]
    [InlineData("@example.com")]
    [InlineData("mert@example")]
    [InlineData("mert@.com")]
    [InlineData("mert@example.")]
    [InlineData("me rt@example.com")]
    [InlineData("mert@exa mple.com")]
    public void AC3_Email_BadShape_Refused(string? email) =>
        Message(Command(email: email), nameof(AddUserCommand.Email)).ShouldBe(UsersMessages.EmailInvalid);

    [Theory]
    [InlineData("a@b.co")]
    [InlineData("Mert.Kaya+x@Boreas.Example.com")]
    [InlineData("  mert@boreas.example  ")]
    public void AC3_Email_GoodShape_Accepted(string email) => _validator.Validate(Command(email: email)).IsValid.ShouldBeTrue();

    [Fact]
    public void AC3_Email_320Accepted_321Refused()
    {
        var local = new string('a', 320 - "@x.co".Length);
        _validator.Validate(Command(email: local + "@x.co")).IsValid.ShouldBeTrue();
        Message(Command(email: local + "a@x.co"), nameof(AddUserCommand.Email)).ShouldBe(UsersMessages.EmailTooLong);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Admin")]
    [InlineData("owner")]
    [InlineData("1")]
    [InlineData("Owner ")]
    public void AC3_Role_MissingOrUnknown_Refused(string? role) =>
        Message(Command(role: role), nameof(AddUserCommand.Role)).ShouldBe(UsersMessages.RoleRequired);

    [Theory]
    [InlineData("Owner")]
    [InlineData("Sales")]
    [InlineData("Finance")]
    [InlineData("Viewer")]
    public void AC3_Role_EachOfTheFour_Accepted(string role) => _validator.Validate(Command(role: role)).IsValid.ShouldBeTrue();

    [Fact]
    public void AC3_Password_9Refused_10And128Accepted_129Refused()
    {
        Message(Command(password: new string('p', 9)), nameof(AddUserCommand.Password)).ShouldBe(UsersMessages.PasswordTooShort);
        _validator.Validate(Command(password: new string('p', 10))).IsValid.ShouldBeTrue();
        _validator.Validate(Command(password: new string('p', 128))).IsValid.ShouldBeTrue();
        Message(Command(password: new string('p', 129)), nameof(AddUserCommand.Password)).ShouldBe(UsersMessages.PasswordTooLong);
        Message(Command(password: null), nameof(AddUserCommand.Password)).ShouldBe(UsersMessages.PasswordTooShort);
    }

    [Fact]
    public void AC3_Password_IsNotTrimmed_SpacesCountTowardsTheLength()
    {
        _validator.Validate(Command(password: "          ")).IsValid.ShouldBeTrue(); // ten spaces
        Message(Command(password: " 12345678 "[..9]), nameof(AddUserCommand.Password)).ShouldBe(UsersMessages.PasswordTooShort);
    }

    [Fact]
    public void AC13_ToString_HidesThePasswordAndTheEmail()
    {
        var text = Command(email: "secret@boreas.example", password: "very-secret-password").ToString();

        text.ShouldNotContain("secret");
        text.ShouldNotContain("boreas");
        text.ShouldNotContain("Mert");
    }
}
