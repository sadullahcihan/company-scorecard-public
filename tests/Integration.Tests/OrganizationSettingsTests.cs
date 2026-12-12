using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-1, AC-2 and AC-3 at the API: the Owner reads the profile of the token's organization and saves its name and fiscal-year start.</summary>
[Trait("Category", "Integration")]
public class OrganizationSettingsTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC1_Get_ReturnsNameMonthZoneCurrencyVersion()
    {
        var organization = await factory.CreateOrganizationAsync("settings-get");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.GetAsync("/api/organization/settings", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.EnumerateObject().Select(p => p.Name).ShouldBe(["name", "fiscalYearStartMonth", "timeZone", "currency", "version"], ignoreOrder: true);
        body.GetProperty("name").GetString().ShouldBe(organization.Name);
        body.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(1); // Ocak on a fresh organization
        body.GetProperty("timeZone").GetString().ShouldBe("Europe/Istanbul");
        body.GetProperty("currency").GetString().ShouldBe("TRY");
        body.GetProperty("version").GetUInt32().ShouldBeGreaterThan(0u);
    }

    [Fact]
    public async Task AC1_Get_SeededOrganizations_StartInOcak()
    {
        var boreas = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        var kuzey = await factory.SignedInClientAsync(SeededUsers.KuzeyOwner, factory.OwnerPassword);

        var boreasSettings = await boreas.GetSettingsAsync();
        var kuzeySettings = await kuzey.GetSettingsAsync();

        boreasSettings.GetProperty("name").GetString().ShouldBe(SeededUsers.BoreasName);
        boreasSettings.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(1);
        kuzeySettings.GetProperty("name").GetString().ShouldBe(SeededUsers.KuzeyName);
        kuzeySettings.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(1);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    [InlineData(0, false)]
    [InlineData(-1, false)] // whitespace only
    public async Task AC2_Name_100Accepted_101Empty_WhitespaceRefused(int length, bool accepted)
    {
        var organization = await factory.CreateOrganizationAsync("settings-name-" + (length < 0 ? "ws" : length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();
        var name = length < 0 ? "   \t " : new string('K', length);

        var response = await owner.PutSettingsAsync(name, 4, seen.VersionOfSettings());

        if (accepted)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await response.ReadJsonAsync()).GetProperty("name").GetString().ShouldBe(name);
            return;
        }

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors.Keys.ShouldContain(key => string.Equals(key, "name", StringComparison.OrdinalIgnoreCase));
        errors.Single().Value.ShouldBe([length == 101 ? "Kurum adı en çok 100 karakter olabilir." : "Kurum adı boş olamaz."]);
        (await owner.GetSettingsAsync()).GetProperty("name").GetString().ShouldBe(organization.Name); // nothing saved
    }

    [Fact]
    public async Task AC2_Name_TrimmedInnerDoubleSpaceKept()
    {
        var organization = await factory.CreateOrganizationAsync("settings-trim");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();

        var response = await owner.PutSettingsAsync("  Yeni  Ad Ltd.  ", 1, seen.VersionOfSettings());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("name").GetString().ShouldBe("Yeni  Ad Ltd.");
        (await owner.GetSettingsAsync()).GetProperty("name").GetString().ShouldBe("Yeni  Ad Ltd.");
    }

    [Fact]
    public async Task AC2_MeShowsNewName()
    {
        var organization = await factory.CreateOrganizationAsync("settings-me");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();

        (await owner.PutSettingsAsync("Yeniden Adlandırıldı A.Ş.", 1, seen.VersionOfSettings())).StatusCode.ShouldBe(HttpStatusCode.OK);

        var me = await (await owner.GetAsync("/api/me", Ct)).ReadJsonAsync();
        me.GetProperty("organization").GetProperty("name").GetString().ShouldBe("Yeniden Adlandırıldı A.Ş.");
    }

    [Fact]
    public async Task AC2_MissingVersion_Gets400WithField_AndSavesNothing()
    {
        var organization = await factory.CreateOrganizationAsync("settings-noversion");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var response = await owner.PutSettingsAsync(new { name = "Sürümsüz", fiscalYearStartMonth = 2 });

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors.Single(e => string.Equals(e.Key, "version", StringComparison.OrdinalIgnoreCase)).Value.ShouldBe(["Sürüm bilgisi gerekli."]);
        (await owner.GetSettingsAsync()).GetProperty("name").GetString().ShouldBe(organization.Name);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("13")]
    [InlineData("-3")]
    [InlineData("\"Nisan\"")]
    [InlineData("4.5")]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("missing")]
    public async Task AC3_Month_0_13_NonNumber_Get400WithField(string month)
    {
        var organization = await factory.CreateOrganizationAsync("settings-month-" + Guid.NewGuid().ToString("N")[..6]);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();
        var json = month == "missing"
            ? $"{{\"name\":\"Ay Testi\",\"version\":{seen.VersionOfSettings()}}}"
            : $"{{\"name\":\"Ay Testi\",\"fiscalYearStartMonth\":{month},\"version\":{seen.VersionOfSettings()}}}";

        var response = await owner.PutAsync("/api/organization/settings", new StringContent(json, System.Text.Encoding.UTF8, "application/json"), Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors.Single(e => e.Key.Contains("month", StringComparison.OrdinalIgnoreCase)).Value.ShouldBe(["Mali yıl başlangıcı Ocak–Aralık arasında bir ay olmalı."]);
        var after = await owner.GetSettingsAsync();
        after.GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(1);
        after.GetProperty("name").GetString().ShouldBe(organization.Name);
    }

    [Fact]
    public async Task AC3_KarneYearUnchangedAfterMonthChange()
    {
        var organization = await factory.CreateOrganizationAsync("settings-karne");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = await (await owner.GetAsync("/api/scorecard/karne?period=year", Ct)).ReadJsonAsync();
        var seen = await owner.GetSettingsAsync();

        var response = await owner.PutSettingsAsync(organization.Name, 7, seen.VersionOfSettings());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(7);
        (await owner.GetSettingsAsync()).GetProperty("fiscalYearStartMonth").GetInt32().ShouldBe(7);
        var after = await (await owner.GetAsync("/api/scorecard/karne?period=year", Ct)).ReadJsonAsync();
        after.GetRawText().ShouldBe(before.GetRawText()); // stored only: the Karne stays calendar-year based until Hedefler
    }

    [Fact]
    public async Task AC3_ZoneAndCurrencyInBody_AreIgnored()
    {
        var organization = await factory.CreateOrganizationAsync("settings-zone");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var seen = await owner.GetSettingsAsync();

        var response = await owner.PutSettingsAsync(new
        {
            name = "Bölge Denemesi",
            fiscalYearStartMonth = 3,
            version = seen.VersionOfSettings(),
            timeZone = "America/New_York",
            currency = "USD",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("timeZone").GetString().ShouldBe("Europe/Istanbul");
        body.GetProperty("currency").GetString().ShouldBe("TRY");
        var stored = await owner.GetSettingsAsync();
        stored.GetProperty("timeZone").GetString().ShouldBe("Europe/Istanbul");
        stored.GetProperty("currency").GetString().ShouldBe("TRY");
    }
}
