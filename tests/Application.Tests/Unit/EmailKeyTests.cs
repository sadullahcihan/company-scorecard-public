using CompanyScorecard.Domain.Entities;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-4 — what "the same e-mail" means: trimmed, culture-invariant lower-case, Turkish dotted and dotless i not folded.</summary>
[Trait("Category", "Unit")]
public class EmailKeyTests
{
    [Theory]
    [InlineData("Mert@Boreas.example", "mert@boreas.example")]
    [InlineData("MERT@X.COM", "mert@x.com")]
    [InlineData("  mert@x.com  ", "mert@x.com")]
    public void AC4_Key_IsTrimmedAndInvariantLowerCase(string email, string key) =>
        User.ToEmailKey(email).ShouldBe(key);

    [Fact]
    public void AC4_TurkishI_IsNotFolded()
    {
        User.ToEmailKey("I@x.com").ShouldBe("i@x.com");
        User.ToEmailKey("İ@x.com").ShouldNotBe("i@x.com");
        User.ToEmailKey("ı@x.com").ShouldNotBe("i@x.com");
        User.ToEmailKey("I@x.com").ShouldNotBe(User.ToEmailKey("ı@x.com"));
    }

    [Fact]
    public void AC4_SettingEmail_SetsTheKey_AndKeepsTheLettersAsTyped()
    {
        var user = new User { Email = "Mert@Boreas.example" };

        user.Email.ShouldBe("Mert@Boreas.example");
        user.EmailKey.ShouldBe("mert@boreas.example");
    }
}
