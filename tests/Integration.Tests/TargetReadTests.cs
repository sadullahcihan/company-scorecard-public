using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-1, AC-2, AC-3, AC-14 (spec 0016): the Hedefler read model on the worked example (clock 10.12.2026).</summary>
[Trait("Category", "Integration")]
public class TargetReadTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC1_WorkedExample_MonthsQuartersYear_PreviousYear()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("read-ac1");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var year = await owner.GetTargetsAsync(2026);

        year.GetProperty("year").GetInt32().ShouldBe(2026);
        year.GetProperty("years").EnumerateArray().Select(y => y.GetInt32()).ShouldBe([2025, 2026, 2027]);
        year.GetProperty("canEdit").GetBoolean().ShouldBeTrue();
        year.GetProperty("monthsWithTarget").GetInt32().ShouldBe(12);

        var january = year.MonthOf(1);
        january.Num("target").ShouldBe(180000m);
        january.Num("collected").ShouldBe(150000m);
        january.Num("difference").ShouldBe(-30000m);
        january.Int("percent").ShouldBe(83);
        january.Num("previousYearCollected").ShouldBe(110000m);
        year.MonthOf(3).Num("difference").ShouldBe(10000m);
        year.MonthOf(3).Int("percent").ShouldBe(105);
        year.MonthOf(11).Num("difference").ShouldBe(120000.50m);
        year.MonthOf(11).Int("percent").ShouldBe(143);
        year.MonthOf(12).GetProperty("inProgress").GetBoolean().ShouldBeTrue();
        year.MonthOf(12).Int("percent").ShouldBe(9);
        year.MonthOf(11).GetProperty("inProgress").GetBoolean().ShouldBeFalse();

        var fourth = year.QuarterOf(4);
        fourth.Num("target").ShouldBe(900000m);
        fourth.Num("collected").ShouldBe(680000.50m);
        fourth.Num("difference").ShouldBe(-219999.50m);
        fourth.Int("percent").ShouldBe(76);

        var totals = year.GetProperty("totals");
        totals.Num("target").ShouldBe(2670000m);
        totals.Num("collected").ShouldBe(2410000.50m);
        totals.Num("difference").ShouldBe(-259999.50m);
        totals.Int("percent").ShouldBe(90);
        totals.Num("previousYearCollected").ShouldBe(1980000m);
    }

    [Fact]
    public async Task AC2_MonthlyCollected_ExcludesCancelled_ByIstanbulDate()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("read-ac2");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var year = await owner.GetTargetsAsync(2026);

        year.MonthOf(9).Num("collected").ShouldBe(270000m); // dated 30.09
        year.MonthOf(10).Num("collected").ShouldBe(250000m); // dated 01.10; the cancelled 100.000 is not counted
    }

    [Fact]
    public async Task AC3_MonthWithoutTarget_HedefYok_NotInSum()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("read-ac3");
        await factory.AddYearOfCollectionsAsync(organization, 2026, TargetsTestData.Collected2026);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var amounts = new decimal?[12];
        amounts[9] = 300000;
        amounts[10] = 280000;
        await owner.PutTargetsOkAsync(2026, null, amounts);

        var year = await owner.GetTargetsAsync(2026);

        year.MonthOf(12).Num("target").ShouldBeNull();
        year.MonthOf(12).Num("difference").ShouldBeNull();
        year.MonthOf(12).Int("percent").ShouldBeNull();
        year.QuarterOf(4).Num("target").ShouldBe(580000m);
        year.QuarterOf(1).Num("target").ShouldBeNull();
        year.GetProperty("monthsWithTarget").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AC3_NotBegun_Dashes()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("read-ac3b");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var next = await owner.GetTargetsAsync(2027);

        next.GetProperty("version").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        for (var month = 1; month <= 12; month++)
        {
            next.MonthOf(month).Num("collected").ShouldBeNull();
            next.MonthOf(month).Num("target").ShouldBeNull();
            next.MonthOf(month).Int("percent").ShouldBeNull();
        }

        next.GetProperty("totals").Num("target").ShouldBeNull();
        next.GetProperty("history").GetArrayLength().ShouldBe(0);
        next.GetProperty("monthsWithTarget").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC3_ZeroQuarter_NoPercent()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("read-ac3z");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var year = await owner.GetTargetsAsync(2026);
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[0] = amounts[1] = amounts[2] = 0;

        var saved = await owner.PutTargetsOkAsync(2026, year.VersionOrNull(), amounts);

        saved.QuarterOf(1).Num("target").ShouldBe(0m);
        saved.QuarterOf(1).Int("percent").ShouldBeNull();
        saved.MonthOf(1).Num("target").ShouldBe(0m);
        saved.MonthOf(1).Int("percent").ShouldBeNull();
    }

    [Fact]
    public async Task AC14_YearWindow_2025_2027_OutsideIs400()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("read-ac14");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.GetAsync("/api/targets?year=current", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.GetAsync("/api/targets?year=2025", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await owner.GetAsync("/api/targets?year=2027", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        foreach (var bad in new[] { "2024", "2028", "abc", "20x6", string.Empty })
        {
            (await owner.GetAsync($"/api/targets?year={bad}", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest, bad);
        }

        (await owner.GetAsync("/api/targets", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AC14_FiscalYearStartChange_LeavesEveryFigure()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("read-fy");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = await (await owner.GetAsync("/api/targets?year=2026", Ct)).Content.ReadAsStringAsync(Ct);

        await factory.QueryDatabaseAsync(async context =>
        {
            await context.Organizations.IgnoreQueryFilters().Where(o => o.Id == organization.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.FiscalYearStartMonth, 4), Ct);
            return 0;
        });

        var after = await (await owner.GetAsync("/api/targets?year=2026", Ct)).Content.ReadAsStringAsync(Ct);
        after.ShouldBe(before);
    }
}
