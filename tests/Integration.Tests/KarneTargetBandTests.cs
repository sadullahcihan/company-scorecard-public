using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-9, AC-10 and AC-12 (spec 0016): the Karne's Hedefe göre durum band, computed by the server in the Karne's one request.</summary>
[Trait("Category", "Integration")]
public class KarneTargetBandTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC9_Quarter_900K_680K_76_22Days_Tag()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("band-q");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var karne = await owner.GetKarneAsync("quarter");
        var band = karne.TargetOf();

        band.Num("amount").ShouldBe(900000m);
        band.Num("collected").ShouldBe(680000.50m);
        band.Num("collected").ShouldBe(karne.GetProperty("cashFlow").Num("collected"));
        band.Int("percent").ShouldBe(76);
        band.Num("remaining").ShouldBe(219999.50m);
        band.Num("exceededBy").ShouldBeNull();
        band.GetProperty("state").GetString().ShouldBe("BELOW");
        band.GetProperty("daysLeft").GetInt32().ShouldBe(22);
        band.GetProperty("changedDuringPeriod").GetBoolean().ShouldBeTrue();
        band.GetProperty("monthsWithoutTarget").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task AC9_Month_NoTag()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("band-m");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var band = (await owner.GetKarneAsync("month")).TargetOf();

        band.Num("amount").ShouldBe(320000m);
        band.Num("collected").ShouldBe(30000m);
        band.Int("percent").ShouldBe(9);
        band.Num("remaining").ShouldBe(290000m);
        band.GetProperty("daysLeft").GetInt32().ShouldBe(22);
        band.GetProperty("changedDuringPeriod").GetBoolean().ShouldBeFalse(); // Aralık changed on 20.11, before 01.12
    }

    [Fact]
    public async Task AC9_Year_Tag()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("band-y");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var band = (await owner.GetKarneAsync("year")).TargetOf();

        band.Num("amount").ShouldBe(2670000m);
        band.Num("collected").ShouldBe(2410000.50m);
        band.Int("percent").ShouldBe(90);
        band.Num("remaining").ShouldBe(259999.50m);
        band.GetProperty("daysLeft").GetInt32().ShouldBe(22);
        band.GetProperty("changedDuringPeriod").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task AC9_LastDay_1Day()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("band-last");
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 31, 20, 0, 0, TimeSpan.Zero)); // 23:00 in Istanbul
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        foreach (var period in new[] { "month", "quarter", "year" })
        {
            (await owner.GetKarneAsync(period)).TargetOf().GetProperty("daysLeft").GetInt32().ShouldBe(1, period);
        }
    }

    [Fact]
    public async Task AC10_Exceeded_Reached_MissingMonth_580K()
    {
        // Exceeded: Aralık collects 358.000 against 320.000.
        var exceeded = await factory.SeedTargetsWorkedExampleAsync("band-exceeded");
        await factory.AddCollectionsAsync(exceeded, await factory.AddJobAsync(exceeded, 1_000_000m), "T-EXC", (Date(2026, 12, 8), 328000m, false));
        var band = (await (await factory.SignedInAsync(exceeded.OwnerEmail)).GetKarneAsync("month")).TargetOf();
        band.Int("percent").ShouldBe(112);
        band.GetProperty("state").GetString().ShouldBe("EXCEEDED");
        band.Num("exceededBy").ShouldBe(38000m);
        band.Num("remaining").ShouldBeNull();

        // Reached: Aralık collects exactly 320.000.
        var reached = await factory.SeedTargetsWorkedExampleAsync("band-reached");
        await factory.AddCollectionsAsync(reached, await factory.AddJobAsync(reached, 1_000_000m), "T-REA", (Date(2026, 12, 8), 290000m, false));
        band = (await (await factory.SignedInAsync(reached.OwnerEmail)).GetKarneAsync("month")).TargetOf();
        band.Int("percent").ShouldBe(100);
        band.GetProperty("state").GetString().ShouldBe("REACHED");
        band.Num("exceededBy").ShouldBeNull();

        // Missing month: Aralık's target cleared; the quarter's target is Ekim + Kasım only.
        var missing = await factory.SeedTargetsWorkedExampleAsync("band-missing");
        var owner = await factory.SignedInAsync(missing.OwnerEmail);
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[11] = null;
        await owner.PutTargetsOkAsync(2026, (await owner.GetTargetsAsync(2026)).VersionOrNull(), amounts);
        band = (await owner.GetKarneAsync("quarter")).TargetOf();
        band.Num("amount").ShouldBe(580000m);
        band.Int("percent").ShouldBe(117);
        band.GetProperty("state").GetString().ShouldBe("EXCEEDED");
        band.Num("exceededBy").ShouldBe(100000.50m);
        band.GetProperty("monthsWithoutTarget").EnumerateArray().Select(m => m.GetInt32()).ShouldBe([12]);
    }

    [Fact]
    public async Task AC10_NoTargetInPeriod_HedefGirilmedi()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("band-none");
        await factory.AddCollectionsAsync(organization, await factory.AddJobAsync(organization, 1_000_000m), "T-NONE", (Date(2026, 11, 4), 45000m, false));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var band = (await owner.GetKarneAsync("quarter")).TargetOf();

        band.GetProperty("state").GetString().ShouldBe("NO_TARGET");
        band.Num("amount").ShouldBeNull();
        band.Num("collected").ShouldBe(45000m);
        band.Int("percent").ShouldBeNull();
        band.Num("remaining").ShouldBeNull();
        band.Num("exceededBy").ShouldBeNull();
        band.GetProperty("monthsWithoutTarget").EnumerateArray().Select(m => m.GetInt32()).ShouldBe([10, 11, 12]);
        band.GetProperty("changedDuringPeriod").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task AC10_ZeroTarget()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("band-zero");
        await factory.AddCollectionsAsync(organization, await factory.AddJobAsync(organization, 1_000_000m), "T-ZERO", (Date(2026, 12, 4), 1000m, false));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var amounts = new decimal?[12];
        amounts[9] = 0;
        amounts[10] = 0;
        amounts[11] = 0;
        await owner.PutTargetsOkAsync(2026, null, amounts);

        var band = (await owner.GetKarneAsync("quarter")).TargetOf();

        band.GetProperty("state").GetString().ShouldBe("ZERO_TARGET");
        band.Num("amount").ShouldBe(0m);
        band.Int("percent").ShouldBeNull();
        band.Num("remaining").ShouldBeNull();
        band.Num("exceededBy").ShouldBeNull();
        band.GetProperty("changedDuringPeriod").GetBoolean().ShouldBeTrue(); // first entry made mid-period
    }

    [Fact]
    public async Task AC10_KarneEmpty_BandShows()
    {
        // Karne Boş: no quote at all (so no job and no collection either), but the year has targets.
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("band-empty");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        await owner.PutTargetsOkAsync(2026, null, TargetsTestData.Targets2026);

        var karne = await owner.GetKarneAsync("quarter");

        karne.GetProperty("quoteCount").GetInt32().ShouldBe(0);
        var band = karne.TargetOf();
        band.Num("amount").ShouldBe(900000m);
        band.Num("collected").ShouldBe(0m);
        band.Int("percent").ShouldBe(0);
        band.Num("remaining").ShouldBe(900000m);
    }

    [Fact]
    public async Task AC14_FiscalYearStartChange_LeavesTheBand()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("band-fy");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = new List<string>();
        foreach (var period in new[] { "month", "quarter", "year" })
        {
            before.Add((await owner.GetKarneAsync(period)).TargetOf().GetRawText());
        }

        await factory.QueryDatabaseAsync(async context =>
        {
            await context.Organizations.IgnoreQueryFilters().Where(o => o.Id == organization.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.FiscalYearStartMonth, 4), Ct);
            return 0;
        });

        var after = new List<string>();
        foreach (var period in new[] { "month", "quarter", "year" })
        {
            after.Add((await owner.GetKarneAsync(period)).TargetOf().GetRawText());
        }

        after.ShouldBe(before);
    }

    [Fact]
    public async Task AC12_Sales_KarneCarriesNoTargetOrCollected()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("band-sales");
        foreach (var email in new[] { organization.OwnerEmail, organization.FinanceEmail, organization.ViewerEmail })
        {
            var reader = await factory.SignedInAsync(email);
            (await reader.GetKarneAsync("quarter")).TargetOf().Num("amount").ShouldBe(900000m, email);
        }

        var sales = await factory.SignedInAsync(organization.SalesEmail);
        foreach (var period in new[] { "month", "quarter", "year" })
        {
            var response = await sales.GetAsync($"/api/scorecard/karne?period={period}", Ct);
            var raw = await response.Content.ReadAsStringAsync(Ct);
            var karne = JsonDocument.Parse(raw).RootElement;
            karne.GetProperty("target").ValueKind.ShouldBe(JsonValueKind.Null, period);
            karne.GetProperty("cashFlow").ValueKind.ShouldBe(JsonValueKind.Null, period);
            foreach (var name in new[] { "\"collected\"", "\"percent\"", "\"remaining\"", "\"exceededBy\"", "\"daysLeft\"" })
            {
                raw.ShouldNotContain(name, Case.Insensitive, period);
            }
        }
    }
}
