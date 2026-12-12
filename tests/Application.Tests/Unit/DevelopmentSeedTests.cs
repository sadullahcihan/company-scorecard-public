using CompanyScorecard.Persistence.Seeding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-9: seed passwords come from the environment and obey the 10-character minimum.</summary>
[Trait("Category", "Unit")]
public class DevelopmentSeedTests
{
    [Fact]
    public async Task AC9_ShortSeedPassword_FailsStartup()
    {
        var configuration = Configuration(owner: "kisa-123", viewer: "yeterince-uzun-1");

        // An empty service provider: start-up must stop before it ever reaches the database.
        var exception = await Should.ThrowAsync<InvalidOperationException>(() =>
            new ServiceCollection().BuildServiceProvider().InitializeDevelopmentDatabaseAsync(configuration, TestContext.Current.CancellationToken));

        exception.Message.ShouldContain(DevelopmentSeedPasswords.OwnerKey);
        exception.Message.ShouldContain("at least 10 characters");
        exception.Message.ShouldNotContain("kisa-123");
    }

    [Theory]
    [InlineData("CHANGE_ME_10+")]
    [InlineData("change_me_but_long_enough")]
    public void AC9_PlaceholderSeedPassword_FailsStartup(string placeholder)
    {
        var exception = Should.Throw<InvalidOperationException>(() =>
            DevelopmentSeedPasswords.FromConfiguration(Configuration(owner: "yeterince-uzun-1", viewer: placeholder)));

        exception.Message.ShouldContain(DevelopmentSeedPasswords.ViewerKey);
        exception.Message.ShouldContain("placeholder");
        exception.Message.ShouldNotContain(placeholder);
    }

    [Fact]
    public void AC9_MissingSeedPassword_FailsWithClearMessage()
    {
        var exception = Should.Throw<InvalidOperationException>(() =>
            DevelopmentSeedPasswords.FromConfiguration(Configuration(owner: "yeterince-uzun-1", viewer: null)));

        exception.Message.ShouldContain(DevelopmentSeedPasswords.ViewerKey);
        exception.Message.ShouldContain("not set");
    }

    [Fact]
    public void AC9_TenCharacterSeedPasswords_AreAccepted()
    {
        var passwords = DevelopmentSeedPasswords.FromConfiguration(Configuration(owner: "0123456789", viewer: "abcdefghij"));

        passwords.Owner.ShouldBe("0123456789");
        passwords.Viewer.ShouldBe("abcdefghij");
    }

    private static IConfiguration Configuration(string? owner, string? viewer) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DevelopmentSeedPasswords.OwnerKey] = owner,
                [DevelopmentSeedPasswords.ViewerKey] = viewer,
            })
            .Build();
}
