using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-3 (spec 0010 requirement 2): an expense may be a job's cost; a job of another organization is not found.</summary>
[Trait("Category", "Integration")]
public class ExpenseJobTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC3_LinkChangeRemove_AnyJobStatus()
    {
        var organization = await factory.StartAsync("job-link");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var taseron = await factory.CategoryIdAsync(organization, "Taşeron");
        var open = await factory.AddJobAsync(organization, 100000m, "Hat otomasyonu");
        var completed = await factory.AddJobAsync(organization, 5000m, "Tamamlanan iş");
        await factory.AddInvoicedItemAsync(organization, completed, "Tek", 5000m, new DateOnly(2026, 11, 1), "FT-1", new DateOnly(2026, 11, 1), 30, 5000m);

        var created = await owner.CreateExpenseAsync(Body(taseron, jobId: open.Id));

        created.GetProperty("job").GetProperty("id").GetGuid().ShouldBe(open.Id);
        created.GetProperty("job").GetProperty("number").GetString().ShouldBe(open.Number);
        created.GetProperty("job").GetProperty("title").GetString().ShouldBe("Hat otomasyonu");

        // Change the link to a completed job (any status), then remove it.
        var changed = await owner.PutExpenseAsync(created.IdOf(), Body(taseron, jobId: completed.Id), created.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        changed.GetProperty("job").GetProperty("number").GetString().ShouldBe(completed.Number);
        var removed = await owner.PutExpenseAsync(created.IdOf(), Body(taseron), changed.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        removed.GetProperty("job").ValueKind.ShouldBe(JsonValueKind.Null);

        var row = (await owner.GetExpenseListAsync("period=month")).GetProperty("items").EnumerateArray().Single();
        row.GetProperty("job").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task AC3_JobOfOtherOrganization_Is404()
    {
        var a = await factory.StartAsync("job-foreign-a");
        var b = await factory.CreateOrganizationAsync("job-foreign-b");
        var jobOfB = await factory.AddJobAsync(b, 1000m, "B işi");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var kira = await factory.CategoryIdAsync(a, "Kira");

        var create = await ownerA.PostExpenseAsync(Body(kira, jobId: jobOfB.Id));
        var unknown = await ownerA.PostExpenseAsync(Body(kira, jobId: Guid.NewGuid()));
        var existing = await ownerA.CreateExpenseAsync(Body(kira));
        var update = await ownerA.PutExpenseAsync(existing.IdOf(), Body(kira, jobId: jobOfB.Id), existing.VersionOf());

        create.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        update.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await factory.ExpenseCountAsync(a)).ShouldBe(1);
    }

    [Fact]
    public async Task AC3_GeneralExpense_MayHaveAnyCategory()
    {
        var organization = await factory.StartAsync("job-general-category");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        foreach (var name in new[] { "Personel", "Malzeme", "Taşeron", "Kira", "Ulaşım", "Genel gider" })
        {
            var created = await owner.CreateExpenseAsync(Body(await factory.CategoryIdAsync(organization, name)));
            created.GetProperty("job").ValueKind.ShouldBe(JsonValueKind.Null);
            created.GetProperty("categoryName").GetString().ShouldBe(name);
        }
    }

    [Fact]
    public async Task AC3_TheJobPicker_ListsTheOrganizationsJobsByNumber_NotAnotherOrganizationsOnes()
    {
        var a = await factory.StartAsync("job-picker-a");
        var b = await factory.CreateOrganizationAsync("job-picker-b");
        var first = await factory.AddJobAsync(a, 100m, "Birinci");
        var second = await factory.AddJobAsync(a, 200m, "İkinci");
        await factory.AddJobAsync(b, 300m, "B işi");
        var viewer = await factory.SignedInAsync(a.ViewerEmail);

        var picker = await viewer.GetAsync("/api/expenses/jobs", Ct).ExpectAsync(HttpStatusCode.OK);

        picker.EnumerateArray().Select(j => (j.GetProperty("number").GetString(), j.GetProperty("title").GetString()))
            .ShouldBe([(first.Number, "Birinci"), (second.Number, "İkinci")]);
    }
}
