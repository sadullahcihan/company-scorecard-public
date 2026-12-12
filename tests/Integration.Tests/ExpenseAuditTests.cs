using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-12 (spec 0010 requirement 10): every change leaves exactly one event log entry with old and new values; entries are append-only.</summary>
[Trait("Category", "Integration")]
public class ExpenseAuditTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC12_CategoryAddRenameDelete_WriteExactlyOneEntryEach_WithOldAndNew()
    {
        var organization = await factory.StartAsync("audit-categories");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);

        var financeId = await factory.UserIdAsync(organization.FinanceEmail);
        var added = await finance.PostCategoryAsync("Ofis").ExpectAsync(HttpStatusCode.Created);
        var id = added.IdOf();
        var renamed = await finance.RenameCategoryAsync(id, "Ofis gideri", added.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        (await finance.DeleteCategoryAsync(id, renamed.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var entries = await factory.EventsOfRecordAsync(id);
        entries.Select(e => e.Event).ShouldBe(["CategoryAdded", "CategoryRenamed", "CategoryDeleted"]);
        entries.ShouldAllBe(e => e.EntityType == "Category" && e.ActorUserId == financeId && e.OrganizationId == organization.Id);

        var add = Payload(entries[0]);
        add.GetProperty("old").ValueKind.ShouldBe(JsonValueKind.Null);
        add.GetProperty("new").GetProperty("name").GetString().ShouldBe("Ofis");
        var rename = Payload(entries[1]);
        rename.GetProperty("old").GetProperty("name").GetString().ShouldBe("Ofis");
        rename.GetProperty("new").GetProperty("name").GetString().ShouldBe("Ofis gideri");
        var delete = Payload(entries[2]);
        delete.GetProperty("old").GetProperty("name").GetString().ShouldBe("Ofis gideri");
        delete.GetProperty("new").ValueKind.ShouldBe(JsonValueKind.Null);
        entries.ShouldAllBe(e => !Payload(e).GetProperty("pastPeriodEdit").GetBoolean());
    }

    [Fact]
    public async Task AC12_ARefusedCategoryChange_LeavesNoEntry()
    {
        var organization = await factory.StartAsync("audit-refused");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await owner.CategoryNamedAsync("Kira");
        var kiraId = kira.IdOf();

        (await owner.RenameCategoryAsync(kiraId, "personel", kira.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await factory.AddExpenseAsync(organization, kiraId, 5m, "2026-12-01", paidOn: "2026-12-01");
        (await owner.DeleteCategoryAsync(kiraId, kira.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await factory.EventsOfRecordAsync(kiraId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AC12_EntriesCannotBeUpdatedOrDeleted()
    {
        var organization = await factory.StartAsync("audit-append-only");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var id = (await owner.PostCategoryAsync("Sabit").ExpectAsync(HttpStatusCode.Created)).IdOf();
        var entry = (await factory.EventsOfRecordAsync(id)).Single();

        // The database trigger is the second layer next to the DbContext guard: raw SQL is refused too.
        var update = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.QueryDatabaseAsync(async context =>
            await context.Database.ExecuteSqlAsync($"UPDATE event_logs SET detail = 'x' WHERE id = {entry.Id}", Ct)));
        var delete = await Should.ThrowAsync<Npgsql.PostgresException>(() => factory.QueryDatabaseAsync(async context =>
            await context.Database.ExecuteSqlAsync($"DELETE FROM event_logs WHERE id = {entry.Id}", Ct)));

        update.SqlState.ShouldNotBeNullOrEmpty();
        delete.SqlState.ShouldNotBeNullOrEmpty();
        (await factory.EventsOfRecordAsync(id)).ShouldHaveSingleItem().Detail.ShouldBe("name=Sabit");
    }

    private static JsonElement Payload(CompanyScorecard.Domain.Entities.EventLog entry) => JsonDocument.Parse(entry.Payload!).RootElement;

    [Fact]
    public async Task AC12_EachChange_WritesExactlyOneEntryWithOldAndNew()
    {
        var organization = await factory.StartAsync("audit-expense");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var financeId = await factory.UserIdAsync(organization.FinanceEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");

        var created = await finance.CreateExpenseAsync(ToPayBody(kira, 100.50m, "2026-12-02", "2026-12-20", supplier: "Anka", note: "ilk"));
        var edited = await finance.PutExpenseAsync(created.IdOf(), ToPayBody(malzeme, 120m, "2026-12-03", "2026-12-22", supplier: "Anka", note: "düzeltildi"), created.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        var paid = await finance.PayExpenseAsync(created.IdOf(), "2026-12-06", edited.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        (await finance.DeleteExpenseAsync(created.IdOf(), paid.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var entries = await factory.EventsOfRecordAsync(created.IdOf());
        entries.Select(e => e.Event).ShouldBe(["ExpenseCreated", "ExpenseUpdated", "ExpensePaid", "ExpenseDeleted"]);
        entries.ShouldAllBe(e => e.EntityType == "Expense" && e.ActorUserId == financeId && e.OrganizationId == organization.Id);

        var create = Payload(entries[0]);
        create.GetProperty("old").ValueKind.ShouldBe(JsonValueKind.Null);
        create.GetProperty("new").GetProperty("amount").GetRawText().ShouldBe("100.50");
        create.GetProperty("new").GetProperty("paymentStatus").GetString().ShouldBe("TO_PAY");
        create.GetProperty("new").GetProperty("dueOn").GetString().ShouldBe("2026-12-20");

        var update = Payload(entries[1]);
        update.GetProperty("old").GetProperty("amount").GetRawText().ShouldBe("100.50");
        update.GetProperty("old").GetProperty("categoryId").GetGuid().ShouldBe(kira);
        update.GetProperty("old").GetProperty("note").GetString().ShouldBe("ilk");
        update.GetProperty("new").GetProperty("amount").GetRawText().ShouldBe("120");
        update.GetProperty("new").GetProperty("categoryId").GetGuid().ShouldBe(malzeme);
        update.GetProperty("new").GetProperty("note").GetString().ShouldBe("düzeltildi");

        var pay = Payload(entries[2]);
        pay.GetProperty("old").GetProperty("paymentStatus").GetString().ShouldBe("TO_PAY");
        pay.GetProperty("new").GetProperty("paymentStatus").GetString().ShouldBe("PAID");
        pay.GetProperty("new").GetProperty("paidOn").GetString().ShouldBe("2026-12-06");
        pay.GetProperty("new").GetProperty("dueOn").ValueKind.ShouldBe(JsonValueKind.Null);

        var delete = Payload(entries[3]);
        delete.GetProperty("new").ValueKind.ShouldBe(JsonValueKind.Null);
        entries.ShouldAllBe(e => e.Detail != null && e.Detail.Length <= 500);
    }

    [Fact]
    public async Task AC12_DeleteKeepsDeletedValues()
    {
        var organization = await factory.StartAsync("audit-delete");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var job = await factory.AddJobAsync(organization, 1000m, "Hat");
        var created = await owner.CreateExpenseAsync(Body(kira, 148250.50m, "2026-12-03", "PAID", "2026-12-04", jobId: job.Id, supplier: "Anka Otomasyon", note: "PLC seti"));

        (await owner.DeleteExpenseAsync(created.IdOf(), created.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await factory.ExpenseCountAsync(organization)).ShouldBe(0);
        var deleted = (await factory.EventsOfRecordAsync(created.IdOf())).Single(e => e.Event == "ExpenseDeleted");
        var old = Payload(deleted).GetProperty("old");
        old.GetProperty("amount").GetRawText().ShouldBe("148250.50");
        old.GetProperty("expenseDate").GetString().ShouldBe("2026-12-03");
        old.GetProperty("categoryId").GetGuid().ShouldBe(kira);
        old.GetProperty("jobId").GetGuid().ShouldBe(job.Id);
        old.GetProperty("supplier").GetString().ShouldBe("Anka Otomasyon");
        old.GetProperty("note").GetString().ShouldBe("PLC seti");
        old.GetProperty("paidOn").GetString().ShouldBe("2026-12-04");
    }

    [Fact]
    public async Task AC12_PastPeriodEditIsFlagged_CurrentMonthIsNot()
    {
        var organization = await factory.StartAsync("audit-past");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        // Created this month: not flagged. Back-dated into November: flagged (it changes a closed month).
        var current = await owner.CreateExpenseAsync(Body(kira, 10m, "2026-12-01"));
        var backdated = await owner.CreateExpenseAsync(Body(kira, 20m, "2026-11-15", "PAID", "2026-11-15"));
        var november = await owner.PostExpenseAsync(Body(kira, 25m, "2026-11-15", "PAID", "2026-11-16")).ExpectAsync(HttpStatusCode.Created);

        // Editing the current month's expense is not flagged; editing the November one is; moving an expense into November is.
        var editedCurrent = await owner.PutExpenseAsync(current.IdOf(), Body(kira, 11m, "2026-12-02"), current.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        await owner.PutExpenseAsync(backdated.IdOf(), Body(kira, 21m, "2026-11-15", "PAID", "2026-11-15"), backdated.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        await owner.PutExpenseAsync(editedCurrent.IdOf(), Body(kira, 11m, "2026-11-30", "PAID", "2026-11-30"), editedCurrent.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        async Task<bool[]> FlagsAsync(Guid id) =>
            (await factory.EventsOfRecordAsync(id)).Select(e => Payload(e).GetProperty("pastPeriodEdit").GetBoolean()).ToArray();

        (await FlagsAsync(current.IdOf())).ShouldBe([false, false, true]);
        (await FlagsAsync(backdated.IdOf())).ShouldBe([true, true]);
        (await FlagsAsync(november.IdOf())).ShouldBe([true]);

        // Deleting a past-period expense is flagged as well.
        (await owner.DeleteExpenseAsync(november.IdOf(), november.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FlagsAsync(november.IdOf())).ShouldBe([true, true]);
    }

    [Fact]
    public async Task AC12_ARefusedChange_LeavesNoEntry()
    {
        var organization = await factory.StartAsync("audit-expense-refused");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var created = await owner.CreateExpenseAsync(Body(kira, 10m));

        (await owner.PutExpenseAsync(created.IdOf(), Body(kira, -1m), created.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await owner.PutExpenseAsync(created.IdOf(), Body(kira, 11m), created.VersionOf() + 7)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await owner.PayExpenseAsync(created.IdOf(), "2026-12-07", created.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.BadRequest); // already paid
        (await owner.DeleteExpenseAsync(created.IdOf(), created.VersionOf() + 7)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await owner.PostExpenseAsync(Body(kira, 0m))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await factory.EventsOfRecordAsync(created.IdOf())).Select(e => e.Event).ShouldBe(["ExpenseCreated"]);
        (await factory.QueryDatabaseAsync(context => context.EventLogs.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organization.Id && e.EntityType == "Expense", Ct))).ShouldBe(1);
    }
}
