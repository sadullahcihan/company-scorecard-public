using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-6 (spec 0016, audit history): one append-only record per set / change / clear, same transaction, grouped newest first.</summary>
[Trait("Category", "Integration")]
public class TargetHistoryTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC6_EverySetChangeClear_WritesOneRecord()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("hist-each");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var amounts = new decimal?[12];
        amounts[0] = 100;
        var first = await owner.PutTargetsOkAsync(2026, null, amounts);
        (await factory.TargetEventsAsync(organization)).Select(e => e.Event).ShouldBe(["TargetSet"]);

        amounts[0] = 200;
        var second = await owner.PutTargetsOkAsync(2026, first.VersionOrNull(), amounts);
        amounts[0] = null;
        await owner.PutTargetsOkAsync(2026, second.VersionOrNull(), amounts);

        (await factory.TargetEventsAsync(organization)).Select(e => e.Event).ShouldBe(["TargetSet", "TargetChanged", "TargetCleared"]);
    }

    [Fact]
    public async Task AC6_ForcedFailureAfterWrite_RollsBackBoth()
    {
        factory.Clock.SetUtcNow(TargetsTestData.Today);
        var organization = await factory.CreateOrganizationAsync("hist-rollback");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var amounts = new decimal?[12];
        amounts[0] = 100;
        await owner.PutTargetsOkAsync(2026, null, amounts);
        var events = (await factory.TargetEventsAsync(organization)).Count;

        // A database trigger that fails the second event insert of a save: the targets and the first event roll back with it.
        await factory.QueryDatabaseAsync(async context =>
        {
            await context.Database.ExecuteSqlRawAsync(
                "CREATE FUNCTION fail_target_event() RETURNS trigger AS $$ BEGIN IF NEW.detail = 'month=2026-02' THEN RAISE EXCEPTION 'forced'; END IF; RETURN NEW; END $$ LANGUAGE plpgsql; " +
                "CREATE TRIGGER fail_target_event BEFORE INSERT ON event_logs FOR EACH ROW EXECUTE FUNCTION fail_target_event();",
                Ct);
            return 0;
        });
        try
        {
            var version = (await owner.GetTargetsAsync(2026)).VersionOrNull();
            amounts[0] = 150;
            amounts[1] = 250;
            var response = await owner.PutTargetsAsync(2026, version, amounts);
            ((int)response.StatusCode).ShouldBe(500);
        }
        finally
        {
            await factory.QueryDatabaseAsync(async context =>
            {
                await context.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_target_event ON event_logs; DROP FUNCTION fail_target_event();", Ct);
                return 0;
            });
        }

        var year = await owner.GetTargetsAsync(2026);
        year.MonthOf(1).Num("target").ShouldBe(100m);
        year.MonthOf(2).Num("target").ShouldBeNull();
        (await factory.TargetEventsAsync(organization)).Count.ShouldBe(events);
    }

    [Fact]
    public async Task AC6_Refused409403401NoChange_WriteNone()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("hist-none");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var before = (await factory.TargetEventsAsync(organization)).Count;
        var amounts = TargetsTestData.Targets2026.ToArray();
        amounts[0] = 1;

        (await owner.PutTargetsAsync(2026, 1, amounts)).StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
        (await finance.PutTargetsAsync(2026, (await owner.GetTargetsAsync(2026)).VersionOrNull(), amounts)).StatusCode.ShouldBe(System.Net.HttpStatusCode.Forbidden);
        (await factory.CreateClient().PutTargetsAsync(2026, null, amounts)).StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);
        amounts[0] = -1;
        (await owner.PutTargetsAsync(2026, (await owner.GetTargetsAsync(2026)).VersionOrNull(), amounts)).StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);

        (await factory.TargetEventsAsync(organization)).Count.ShouldBe(before);
    }

    [Fact]
    public async Task AC6_UpdateDeleteRefused_DbAndContext()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("hist-append");
        var events = await factory.TargetEventsAsync(organization);
        var id = events[0].Id;

        await Should.ThrowAsync<InvalidOperationException>(() => factory.QueryDatabaseAsync(async context =>
        {
            var entry = await context.EventLogs.IgnoreQueryFilters().SingleAsync(e => e.Id == id, Ct);
            entry.Detail = "month=2026-02";
            return await context.SaveChangesAsync(Ct);
        }));
        await Should.ThrowAsync<InvalidOperationException>(() => factory.QueryDatabaseAsync(async context =>
        {
            context.EventLogs.Remove(await context.EventLogs.IgnoreQueryFilters().SingleAsync(e => e.Id == id, Ct));
            return await context.SaveChangesAsync(Ct);
        }));
        await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.QueryDatabaseAsync(context =>
            context.Database.ExecuteSqlRawAsync("UPDATE event_logs SET detail = 'x' WHERE entity_type = 'Target'", Ct)));
        await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.QueryDatabaseAsync(context =>
            context.Database.ExecuteSqlRawAsync("DELETE FROM event_logs WHERE entity_type = 'Target'", Ct)));
    }

    [Fact]
    public async Task AC6_GroupedNewestFirst_IstanbulTime_DeactivatedActorName()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("hist-groups");
        await factory.QueryDatabaseAsync(async context =>
        {
            await context.Users.IgnoreQueryFilters().Where(u => u.Id == organization.OwnerId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, CompanyScorecard.Domain.Enums.UserStatus.Deactivated), Ct);
            return 0;
        });
        var finance = await factory.SignedInAsync(organization.FinanceEmail);

        var history = (await finance.GetTargetsAsync(2026)).GetProperty("history");

        history.GetArrayLength().ShouldBe(3);
        history[0].GetProperty("savedAt").GetDateTimeOffset().ShouldBe(TargetsTestData.At(2026, 11, 20));
        history[1].GetProperty("savedAt").GetDateTimeOffset().ShouldBe(TargetsTestData.At(2026, 11, 3));
        history[2].GetProperty("savedAt").GetDateTimeOffset().ShouldBe(TargetsTestData.At(2025, 12, 15));
        history[0].GetProperty("actorName").GetString().ShouldBe($"Owner {organization.OwnerEmail.Split('@')[0]["owner-".Length..]}");
        history[2].GetProperty("changes").GetArrayLength().ShouldBe(12);
        history[0].GetProperty("changes")[0].GetProperty("month").GetInt32().ShouldBe(12);
        history[0].GetProperty("changes")[0].Num("old").ShouldBe(300000m);
        history[0].GetProperty("changes")[0].Num("new").ShouldBe(320000m);
    }

    [Fact]
    public async Task AC6_AfterMonthStartTag_03Nov_Ekim_Not20Nov_Aralik()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("hist-tag");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var history = (await owner.GetTargetsAsync(2026)).GetProperty("history");

        var octoberChange = history[1].GetProperty("changes")[0];
        octoberChange.GetProperty("month").GetInt32().ShouldBe(10);
        octoberChange.GetProperty("afterMonthStart").GetBoolean().ShouldBeTrue(); // 03.11 after Ekim began
        var decemberChange = history[0].GetProperty("changes")[0];
        decemberChange.GetProperty("afterMonthStart").GetBoolean().ShouldBeFalse(); // 20.11 before Aralık began
        history[2].GetProperty("changes").EnumerateArray().ShouldAllBe(c => !c.GetProperty("afterMonthStart").GetBoolean());
    }

    [Fact]
    public async Task AC6_MoreThanThreeChanges_ArriveAsOneGroup()
    {
        var organization = await factory.SeedTargetsWorkedExampleAsync("hist-many");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var year = await owner.GetTargetsAsync(2026);
        var amounts = TargetsTestData.Targets2026.Select(a => a + 1).ToArray();

        var saved = await owner.PutTargetsOkAsync(2026, year.VersionOrNull(), amounts);

        saved.GetProperty("history")[0].GetProperty("changes").GetArrayLength().ShouldBe(12);
        saved.GetProperty("history").GetArrayLength().ShouldBe(4);
    }
}
