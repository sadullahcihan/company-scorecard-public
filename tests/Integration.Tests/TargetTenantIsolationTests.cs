using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-13 (spec 0016, sensitive: tenant isolation): targets, history and collections of organization B never reach A.</summary>
[Trait("Category", "Integration")]
public class TargetTenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC13_UserOfA_SeesAndSavesOnlyA()
    {
        var b = await factory.SeedTargetsWorkedExampleAsync("iso-b"); // B: the full example
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var a = await factory.CreateOrganizationAsync("iso-a");
        await factory.AddYearOfCollectionsAsync(a, 2026, Enumerable.Repeat(1000m, 12).ToArray());
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var amounts = new decimal?[12];
        amounts[0] = 5000;

        var empty = await ownerA.GetTargetsAsync(2026);
        empty.GetProperty("monthsWithTarget").GetInt32().ShouldBe(0);
        empty.GetProperty("history").GetArrayLength().ShouldBe(0);
        empty.MonthOf(1).Num("collected").ShouldBe(1000m);
        empty.GetProperty("totals").Num("previousYearCollected").ShouldBe(0m);

        var saved = await ownerA.PutTargetsOkAsync(2026, null, amounts);
        saved.GetProperty("totals").Num("target").ShouldBe(5000m);
        saved.GetProperty("history").GetArrayLength().ShouldBe(1);
        (await factory.TargetEventsAsync(b)).Count.ShouldBe(12 + 1 + 1);
        (await factory.TargetRowCountAsync(b)).ShouldBe(12);
    }

    [Fact]
    public async Task AC13_OrgIdInBodyQueryHeader_Ignored()
    {
        var b = await factory.SeedTargetsWorkedExampleAsync("iso-ignore-b");
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var a = await factory.CreateOrganizationAsync("iso-ignore-a");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        ownerA.DefaultRequestHeaders.Add("X-Organization-Id", b.Id.ToString());

        var read = await ownerA.GetAsync($"/api/targets?year=2026&organizationId={b.Id}", Ct);
        var year = await read.ReadJsonAsync();
        year.GetProperty("monthsWithTarget").GetInt32().ShouldBe(0);

        var response = await ownerA.PutAsJsonAsync(
            $"/api/targets/2026?organizationId={b.Id}",
            new { organizationId = b.Id, version = (uint?)null, months = Enumerable.Range(1, 12).Select(m => new { month = m, amount = m == 1 ? 7m : (decimal?)null }).ToArray() },
            Ct);

        response.IsSuccessStatusCode.ShouldBeTrue();
        (await factory.TargetRowCountAsync(a)).ShouldBe(1);
        (await factory.TargetRowCountAsync(b)).ShouldBe(12);
    }

    [Fact]
    public async Task AC13_SaveByA_LeavesBTargetsAndHistory()
    {
        var b = await factory.SeedTargetsWorkedExampleAsync("iso-save-b");
        var historyBefore = (await factory.TargetEventsAsync(b)).Select(e => (e.Id, e.Payload)).ToList();
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var a = await factory.CreateOrganizationAsync("iso-save-a");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);

        await ownerA.PutTargetsOkAsync(2026, null, Enumerable.Repeat<decimal?>(1m, 12).ToArray());

        (await factory.TargetEventsAsync(b)).Select(e => (e.Id, e.Payload)).ToList().ShouldBe(historyBefore);
        var ownerB = await factory.SignedInAsync(b.OwnerEmail);
        (await ownerB.GetTargetsAsync(2026)).GetProperty("totals").Num("target").ShouldBe(2670000m);
    }
}
