using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-5 at the API: a stale version is a 409 that writes nothing; two saves from one version cannot both win.</summary>
[Trait("Category", "Integration")]
public class OrganizationSettingsConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string ConflictText = "Kurum bilgileri bu arada değişti.";

    [Fact]
    public async Task AC5_SecondSaveFromSameVersion_Gets409_WritesNothing()
    {
        var organization = await factory.CreateOrganizationAsync("conc-second");
        var first = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = (await first.GetSettingsAsync()).VersionOfSettings();

        var winner = await first.PutSettingsAsync("Birinci Ad", 2, seen);
        var loser = await second.PutSettingsAsync("İkinci Ad", 9, seen);

        winner.StatusCode.ShouldBe(HttpStatusCode.OK);
        await loser.ShouldBeProblemAsync(HttpStatusCode.Conflict);
        (await loser.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(ConflictText);
        var stored = await first.GetSettingsAsync();
        stored.GetProperty("name").GetString().ShouldBe("Birinci Ad");
        stored.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(2);
        (await factory.OrganizationEventsAsync(organization)).Select(e => e.Event).Order().ShouldBe(["FiscalYearStartChanged", "NameChanged"]); // the winner's two, nothing of the loser
    }

    [Fact]
    public async Task AC5_StaleVersion_NoOpSave_IsAlso409()
    {
        var organization = await factory.CreateOrganizationAsync("conc-noop");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = (await owner.GetSettingsAsync()).VersionOfSettings();
        (await owner.PutSettingsAsync("Değişti", 1, seen)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var stale = await owner.PutSettingsAsync("Değişti", 1, seen); // same values as stored, but an old version

        await stale.ShouldBeProblemAsync(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AC5_ConcurrentSaves_OneWins()
    {
        var organization = await factory.CreateOrganizationAsync("conc-race");
        var one = await factory.SignedInAsync(organization.OwnerEmail);
        var two = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = (await one.GetSettingsAsync()).VersionOfSettings();

        var responses = await Task.WhenAll(
            one.PutSettingsAsync("Yarış Bir", 3, seen),
            two.PutSettingsAsync("Yarış İki", 4, seen));

        responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        var winner = responses.Single(r => r.StatusCode == HttpStatusCode.OK);
        var stored = await one.GetSettingsAsync();
        stored.GetProperty("name").GetString().ShouldBe((await winner.ReadJsonAsync()).GetProperty("name").GetString());
        (await factory.OrganizationEventsAsync(organization)).Count.ShouldBe(2); // one save: name and month, nothing from the loser
    }

    [Fact]
    public async Task AC5_SaveAfterReload_Succeeds()
    {
        var organization = await factory.CreateOrganizationAsync("conc-reload");
        var first = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = (await first.GetSettingsAsync()).VersionOfSettings();
        (await first.PutSettingsAsync("Önce Ben", 5, seen)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await second.PutSettingsAsync("Sonra Ben", 6, seen)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var reloaded = await second.GetSettingsAsync();
        var retry = await second.PutSettingsAsync("Sonra Ben", 6, reloaded.VersionOfSettings());

        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await retry.ReadJsonAsync();
        body.GetProperty("name").GetString().ShouldBe("Sonra Ben");
        body.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(6);
        body.VersionOfSettings().ShouldNotBe(reloaded.VersionOfSettings());
    }
}
