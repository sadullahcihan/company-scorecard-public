using System.Net;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-7 (spec 0016): two Owners, one year — the second save is refused as a conflict and writes nothing.</summary>
[Trait("Category", "Integration")]
public class TargetConcurrencyTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC7_SecondOwner409_NoTargetNoHistory()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("conc-ac7");
        var first = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(organization.OwnerEmail);
        var version = (await first.GetTargetsAsync(2026)).VersionOrNull();
        (await second.GetTargetsAsync(2026)).VersionOrNull().ShouldBe(version);
        var events = (await factory.TargetEventsAsync(organization)).Count;
        var a = TargetsTestData.Targets2026.ToArray();
        a[0] = 111111;
        await first.PutTargetsOkAsync(2026, version, a);
        var b = TargetsTestData.Targets2026.ToArray();
        b[1] = 222222;

        var response = await second.PutTargetsAsync(2026, version, b);

        await response.ShouldBePlainProblemAsync(HttpStatusCode.Conflict, "Hedefler bu arada değişti.");
        var year = await first.GetTargetsAsync(2026);
        year.MonthOf(2).Num("target").ShouldBe(180000m);
        year.MonthOf(1).Num("target").ShouldBe(111111m);
        (await factory.TargetEventsAsync(organization)).Count.ShouldBe(events + 1);
    }

    [Fact]
    public async Task AC7_StaleNoChangeSave_IsAlso409()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("conc-nochange");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var version = (await owner.GetTargetsAsync(2026)).VersionOrNull();
        var a = TargetsTestData.Targets2026.ToArray();
        a[0] = 5;
        await owner.PutTargetsOkAsync(2026, version, a);

        (await owner.PutTargetsAsync(2026, version, a)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AC7_ParallelFirstSaves_One409_No500()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("conc-parallel");
        var clients = new[] { await factory.SignedInAsync(organization.OwnerEmail), await factory.SignedInAsync(organization.OwnerEmail) };
        var first = TargetsTestData.Targets2026.ToArray();
        var other = TargetsTestData.Targets2026.ToArray();
        other[0] = 1;

        var responses = await Task.WhenAll(clients[0].PutTargetsAsync(2026, null, first), clients[1].PutTargetsAsync(2026, null, other));

        responses.Select(r => (int)r.StatusCode).Order().ShouldBe([200, 409]);
        (await factory.TargetRowCountAsync(organization)).ShouldBe(12);
        (await factory.TargetEventsAsync(organization)).Count.ShouldBe(12);
    }

    [Fact]
    public async Task AC7_AfterReload_Succeeds()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("conc-reload");
        var first = await factory.SignedInAsync(organization.OwnerEmail);
        var second = await factory.SignedInAsync(organization.OwnerEmail);
        var staleVersion = (await second.GetTargetsAsync(2026)).VersionOrNull();
        var a = TargetsTestData.Targets2026.ToArray();
        a[0] = 111111;
        await first.PutTargetsOkAsync(2026, staleVersion, a);
        var b = a.ToArray();
        b[1] = 222222;
        (await second.PutTargetsAsync(2026, staleVersion, b)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var fresh = await second.GetTargetsAsync(2026);
        var saved = await second.PutTargetsOkAsync(2026, fresh.VersionOrNull(), b);

        saved.MonthOf(2).Num("target").ShouldBe(222222m);
    }
}
