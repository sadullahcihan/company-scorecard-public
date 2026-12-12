using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-4 and AC-5 (spec 0016): saving the twelve months in one request, history only for changed months, server-side field rules.</summary>
[Trait("Category", "Integration")]
public class TargetSaveTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC4_KasimAralik_OneRequest_TwoRecords_Total2690000()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("save-ac4");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = (await factory.TargetEventsAsync(organization)).Count;
        var year = await owner.GetTargetsAsync(2026);
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[10] = 260000;
        amounts[11] = 360000;

        var saved = await owner.PutTargetsOkAsync(2026, year.VersionOrNull(), amounts);

        saved.GetProperty("changedMonths").EnumerateArray().Select(m => m.GetInt32()).ShouldBe([11, 12]);
        saved.GetProperty("totals").Num("target").ShouldBe(2690000m);
        var events = (await factory.TargetEventsAsync(organization)).Skip(before).ToList();
        events.Count.ShouldBe(2);
        events.Select(e => e.Event).ShouldAllBe(e => e == "TargetChanged");
        events.Select(e => e.Detail).ShouldBe(["month=2026-11", "month=2026-12"]);
        events[0].OldNew().ShouldBe((280000m, 260000m));
        events[1].OldNew().ShouldBe((320000m, 360000m));
        events.Select(e => e.ActorUserId).ShouldAllBe(a => a == organization.OwnerId);
        events.Select(e => e.CreatedAt).Distinct().Count().ShouldBe(1);
    }

    [Fact]
    public async Task AC4_NoChange_WritesNothing()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("save-nochange");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = (await factory.TargetEventsAsync(organization)).Count;
        var year = await owner.GetTargetsAsync(2026);

        var saved = await owner.PutTargetsOkAsync(2026, year.VersionOrNull(), TargetsTestData.Targets2026);

        saved.GetProperty("changedMonths").GetArrayLength().ShouldBe(0);
        saved.VersionOrNull().ShouldBe(year.VersionOrNull());
        (await factory.TargetEventsAsync(organization)).Count.ShouldBe(before);
    }

    [Fact]
    public async Task AC4_Clear_RecordsToDash()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("save-clear");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var year = await owner.GetTargetsAsync(2026);
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[7] = null;

        var saved = await owner.PutTargetsOkAsync(2026, year.VersionOrNull(), amounts);

        saved.MonthOf(8).Num("target").ShouldBeNull();
        saved.GetProperty("monthsWithTarget").GetInt32().ShouldBe(11);
        var last = (await factory.TargetEventsAsync(organization)).Last();
        last.Event.ShouldBe("TargetCleared");
        last.OldNew().ShouldBe((150000m, (decimal?)null));
        (await factory.TargetRowCountAsync(organization)).ShouldBe(11);
    }

    [Fact]
    public async Task AC4_Zero_IsDistinctFromNone()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("save-zero");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var year = await owner.GetTargetsAsync(2026);
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[7] = 0;

        var saved = await owner.PutTargetsOkAsync(2026, year.VersionOrNull(), amounts);

        saved.MonthOf(8).Num("target").ShouldBe(0m);
        saved.GetProperty("monthsWithTarget").GetInt32().ShouldBe(12);
        (await factory.TargetEventsAsync(organization)).Last().OldNew().ShouldBe((150000m, 0m));
    }

    [Fact]
    public async Task AC4_FirstSave_WritesTargetSetForEveryMonth()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("save-first");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var saved = await owner.PutTargetsOkAsync(2027, null, TargetsTestData.Targets2026);

        saved.VersionOrNull().ShouldNotBeNull();
        var events = await factory.TargetEventsAsync(organization);
        events.Count.ShouldBe(12);
        events.ShouldAllBe(e => e.Event == "TargetSet");
    }

    public static TheoryData<decimal, string> RefusedAmounts() => new()
    {
        { 200000.5m, "Kuruş girilmez; tam lira yaz." },
        { -50000m, "Tutar 0 veya daha büyük olmalı." },
        { 1000000000m, "Tutar en çok 999.999.999 olabilir." },
    };

    [Theory]
    [MemberData(nameof(RefusedAmounts))]
    public async Task AC5_Server400_NamesMonth_NothingSaved(decimal amount, string message)
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("save-ac5-" + (int)amount);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var before = (await factory.TargetEventsAsync(organization)).Count;
        var year = await owner.GetTargetsAsync(2026);
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[10] = 111111; // a valid change in the same request must not be saved either
        amounts[4] = amount;

        var response = await owner.PutTargetsAsync(2026, year.VersionOrNull(), amounts);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors.ShouldContainKey("Months[4].Amount");
        errors["Months[4].Amount"].ShouldBe([message]);
        (await owner.GetTargetsAsync(2026)).MonthOf(11).Num("target").ShouldBe(280000m);
        (await factory.TargetEventsAsync(organization)).Count.ShouldBe(before);
    }

    [Fact]
    public async Task AC5_Boundaries_ZeroAndMaximum_Accepted()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("save-bounds");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var amounts = new decimal?[12];
        amounts[0] = 0;
        amounts[1] = 999999999;

        var saved = await owner.PutTargetsOkAsync(2026, null, amounts);

        saved.MonthOf(2).Num("target").ShouldBe(999999999m);
    }

    [Fact]
    public async Task AC5_NotTwelveMonths_Is400_AndYearOutsideWindow_Is400()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("save-shape");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        (await owner.PutAsJsonAsync("/api/targets/2026", new { version = (uint?)null, months = new[] { new { month = 1, amount = 5 } } }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.PutAsJsonAsync("/api/targets/2026", new { version = (uint?)null }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.PutTargetsAsync(2030, null, new decimal?[12])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
