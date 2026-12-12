using CompanyScorecard.WebAPI.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-9: the JWT signing key comes from the environment and is never the published placeholder.</summary>
[Trait("Category", "Unit")]
public class ScorecardSettingsTests
{
    private const string ConnectionString = "Host=localhost;Database=unused";

    [Theory]
    [InlineData("CHANGE_ME_AT_LEAST_32_CHARACTERS_LONG")]
    [InlineData("a-real-looking-prefix-change_me-and-more-characters")]
    public void AC9_PlaceholderJwtKey_FailsStartup(string placeholder)
    {
        var exception = Should.Throw<InvalidOperationException>(() =>
            ScorecardSettings.FromConfiguration(Configuration(placeholder), Production()));

        exception.Message.ShouldContain(ScorecardSettings.JwtKeyVariable);
        exception.Message.ShouldContain("placeholder");
        exception.Message.ShouldNotContain(placeholder);
    }

    [Fact]
    public void AC9_ShortJwtKey_FailsStartup()
    {
        var exception = Should.Throw<InvalidOperationException>(() =>
            ScorecardSettings.FromConfiguration(Configuration(new string('k', 31)), Production()));

        exception.Message.ShouldContain(ScorecardSettings.JwtKeyVariable);
        exception.Message.ShouldContain("at least 32 characters");
    }

    [Fact]
    public void AC9_RealJwtKey_IsAccepted()
    {
        var key = new string('k', 32);

        var settings = ScorecardSettings.FromConfiguration(Configuration(key), Production());

        settings.JwtSigningKey.ShouldBe(key);
        settings.ConnectionString.ShouldBe(ConnectionString);
    }

    private static IHostEnvironment Production()
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        return environment;
    }

    private static IConfiguration Configuration(string jwtKey) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ScorecardSettings.DatabaseVariable] = ConnectionString,
                [ScorecardSettings.JwtKeyVariable] = jwtKey,
            })
            .Build();
}
