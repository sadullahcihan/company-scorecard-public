using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-15 (spec 0010 requirement 12): another organization's expenses, categories and jobs behave as if they do not exist.</summary>
[Trait("Category", "Integration")]
public class ExpenseTenantIsolationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC15_CategoriesOfB_AreInvisibleToA_ByListAndByWrite()
    {
        var a = await factory.StartAsync("iso-cat-a");
        var b = await factory.CreateOrganizationAsync("iso-cat-b");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var ownerB = await factory.SignedInAsync(b.OwnerEmail);
        var secretB = await ownerB.PostCategoryAsync("Yalnız B").ExpectAsync(HttpStatusCode.Created);

        (await ownerA.GetCategoriesAsync()).EnumerateArray().Select(c => c.GetProperty("name").GetString()).ShouldNotContain("Yalnız B");

        // By guessed id: renaming or deleting another organization's category is 404 and changes nothing.
        (await ownerA.RenameCategoryAsync(secretB.IdOf(), "Ele geçti", secretB.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ownerA.DeleteCategoryAsync(secretB.IdOf(), secretB.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ownerB.CategoryNamedAsync("Yalnız B")).VersionOf().ShouldBe(secretB.VersionOf());
        (await factory.EventsOfRecordAsync(secretB.IdOf())).Count.ShouldBe(1);
    }

    [Fact]
    public async Task AC15_ACategoryNameOfB_DoesNotBlockA()
    {
        var a = await factory.StartAsync("iso-name-a");
        var b = await factory.CreateOrganizationAsync("iso-name-b");
        await (await factory.SignedInAsync(b.OwnerEmail)).PostCategoryAsync("Ortak ad").ExpectAsync(HttpStatusCode.Created);

        (await (await factory.SignedInAsync(a.OwnerEmail)).PostCategoryAsync("Ortak ad")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC15_BodyOrganizationIdIsIgnored_ForCategories()
    {
        var a = await factory.StartAsync("iso-body-a");
        var b = await factory.CreateOrganizationAsync("iso-body-b");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);

        var created = await ownerA.PostAsJsonAsync("/api/expense-categories", new { name = "Sızıntı", organizationId = b.Id }, Ct).ExpectAsync(HttpStatusCode.Created);

        (await ownerA.CategoryNamedAsync("Sızıntı")).IdOf().ShouldBe(created.IdOf());
        (await (await factory.SignedInAsync(b.OwnerEmail)).GetCategoriesAsync()).EnumerateArray().Select(c => c.GetProperty("name").GetString()).ShouldNotContain("Sızıntı");
    }

    [Fact]
    public async Task AC15_ExpensesCategoriesJobsOfB_AreInvisibleToA_ByIdListTotalsSearchPickers()
    {
        var a = await factory.StartAsync("iso-a");
        var b = await factory.CreateOrganizationAsync("iso-b");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var ownerB = await factory.SignedInAsync(b.OwnerEmail);
        var kiraA = await factory.CategoryIdAsync(a, "Kira");
        var kiraB = await factory.CategoryIdAsync(b, "Kira");
        var jobB = await factory.AddJobAsync(b, 5000m, "Gizli B işi");
        var ofA = await factory.AddExpenseAsync(a, kiraA, 10m, "2026-12-01", paidOn: "2026-12-01", note: "ortak sözcük");
        var ofB = await ownerB.CreateExpenseAsync(Body(kiraB, 777m, jobId: jobB.Id, note: "gizli sözcük ortak sözcük"));

        // By id: 404, and the tenant filter hides it from every write too.
        (await ownerA.GetExpenseAsync(ofB.IdOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ownerA.PutExpenseAsync(ofB.IdOf(), Body(kiraA, 1m), ofB.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ownerA.PayExpenseAsync(ofB.IdOf(), "2026-12-07", ofB.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ownerA.DeleteExpenseAsync(ofB.IdOf(), ofB.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // List, totals, search, filters by B's ids and the pickers: as if B did not exist.
        var list = await ownerA.GetExpenseListAsync("period=all");
        list.ExpenseIdsOf().ShouldBe([ofA]);
        list.GetProperty("totals").GetProperty("total").GetRawText().ShouldBe("10.00");
        (await ownerA.GetExpenseListAsync("period=all&search=gizli")).GetProperty("count").GetInt32().ShouldBe(0);
        (await ownerA.GetExpenseListAsync($"period=all&categoryId={kiraB}")).GetProperty("count").GetInt32().ShouldBe(0);
        (await ownerA.GetExpenseListAsync($"period=all&jobId={jobB.Id}")).GetProperty("count").GetInt32().ShouldBe(0);
        (await ownerA.GetAsync("/api/expenses/jobs", Ct).ExpectAsync(HttpStatusCode.OK)).GetArrayLength().ShouldBe(0);
        (await ownerA.GetCategoriesAsync()).EnumerateArray().Select(c => c.IdOf()).ShouldNotContain(kiraB);

        // Nothing of B changed, and B still sees it all.
        (await ownerB.GetExpenseAsync(ofB.IdOf()).ExpectAsync(HttpStatusCode.OK)).VersionOf().ShouldBe(ofB.VersionOf());
        (await ownerB.GetAsync("/api/expenses/jobs", Ct).ExpectAsync(HttpStatusCode.OK)).GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task AC15_BodyOrganizationIdIsIgnored()
    {
        var a = await factory.StartAsync("iso-body-expense-a");
        var b = await factory.CreateOrganizationAsync("iso-body-expense-b");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var kiraA = await factory.CategoryIdAsync(a, "Kira");

        var created = await ownerA.CreateExpenseAsync(Body(kiraA, 12m).With("organizationId", b.Id));
        var viaQuery = await ownerA.GetExpenseListAsync($"period=all&organizationId={b.Id}");

        var stored = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == created.IdOf(), Ct));
        stored.OrganizationId.ShouldBe(a.Id);
        viaQuery.ExpenseIdsOf().ShouldBe([created.IdOf()]);
        (await (await factory.SignedInAsync(b.OwnerEmail)).GetExpenseListAsync("period=all")).GetProperty("count").GetInt32().ShouldBe(0);
    }
}
