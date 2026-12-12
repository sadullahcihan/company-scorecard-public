using System.Net;
using System.Net.Http.Json;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-11 (spec 0010 requirement 7): the category list, add, rename and delete through the API, on PostgreSQL.</summary>
[Trait("Category", "Integration")]
public class ExpenseCategoryCrudTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly string[] _defaults = ["Genel gider", "Kira", "Malzeme", "Personel", "Taşeron", "Ulaşım"];

    [Fact]
    public async Task AC11_NewOrganization_ListsTheSixDefaults_ByName_WithZeroCounts()
    {
        var organization = await factory.StartAsync("cat-defaults");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);

        var list = (await finance.GetCategoriesAsync()).EnumerateArray().ToList();

        list.Select(c => c.GetProperty("name").GetString()).ShouldBe(_defaults);
        list.ShouldAllBe(c => c.GetProperty("expenseCount").GetInt32() == 0);
    }

    [Fact]
    public async Task AC11_AddRename_UniqueIgnoringTurkishCase()
    {
        var organization = await factory.StartAsync("cat-unique");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        var added = await owner.PostCategoryAsync("Işık").ExpectAsync(HttpStatusCode.Created);
        added.GetProperty("name").GetString().ShouldBe("Işık");

        // "ışık" differs from "Işık" only by Turkish letter case (I/ı): refused on the name field, on add and on rename.
        var duplicate = await owner.PostCategoryAsync("ışık");
        await duplicate.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await duplicate.FieldErrorsAsync()).ShouldContainKey("Name");
        (await owner.PostCategoryAsync("personel")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var kira = await owner.CategoryNamedAsync("Kira");
        var clash = await owner.RenameCategoryAsync(kira.GetProperty("id").GetGuid(), "PERSONEL", kira.GetProperty("version").GetUInt32());
        clash.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await clash.FieldErrorsAsync())["Name"].ShouldBe(["Bu adda bir kategori var."]);

        // Renaming a category to its own name in another case is allowed (it does not clash with itself).
        var renamed = await owner.RenameCategoryAsync(kira.GetProperty("id").GetGuid(), "KİRA", kira.GetProperty("version").GetUInt32()).ExpectAsync(HttpStatusCode.OK);
        renamed.GetProperty("name").GetString().ShouldBe("KİRA");

        // Another organization may use the same names.
        var other = await factory.CreateOrganizationAsync("cat-unique-other");
        (await (await factory.SignedInAsync(other.OwnerEmail)).PostCategoryAsync("Işık")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC11_NameIsRequired_AtMost40Characters_Trimmed()
    {
        var organization = await factory.StartAsync("cat-name-rules");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        foreach (var name in new string?[] { null, "", "   " })
        {
            var refused = await owner.PostCategoryAsync(name);
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await refused.FieldErrorsAsync())["Name"].ShouldBe(["Kategori adı gerekli."]);
        }

        var tooLong = await owner.PostCategoryAsync(new string('a', 41));
        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooLong.FieldErrorsAsync())["Name"].ShouldBe(["Kategori adı en fazla 40 karakter olabilir."]);

        var boundary = await owner.PostCategoryAsync("  " + new string('b', 40) + "  ").ExpectAsync(HttpStatusCode.Created);
        boundary.GetProperty("name").GetString().ShouldBe(new string('b', 40));
    }

    [Fact]
    public async Task AC11_UsedCategory_CannotBeDeleted_AlsoWithStaleList()
    {
        var organization = await factory.StartAsync("cat-used");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var category = await owner.PostCategoryAsync("Ofis gideri").ExpectAsync(HttpStatusCode.Created);
        var id = category.GetProperty("id").GetGuid();
        var staleVersion = category.GetProperty("version").GetUInt32();

        // The list the caller holds still shows the category as unused when another user records an expense against it.
        await factory.AddExpenseAsync(organization, id, 250m, "2026-12-01", paidOn: "2026-12-01");

        var refused = await owner.DeleteCategoryAsync(id, staleVersion);

        await refused.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await refused.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Bu kategori giderlerde kullanıldığı için silinemez.");
        (await owner.CategoryNamedAsync("Ofis gideri")).GetProperty("expenseCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC11_ForeignKey_RefusesTheDeleteOfAUsedCategory_WhenAnExpenseLandsAfterTheRuleCheck()
    {
        var organization = await factory.StartAsync("cat-fk-race");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var category = await owner.PostCategoryAsync("Yarış").ExpectAsync(HttpStatusCode.Created);
        var id = category.GetProperty("id").GetGuid();

        // The loser of the race: loaded the category, then an expense was recorded, then the delete is saved.
        var options = new DbContextOptionsBuilder<ScorecardDbContext>().UseNpgsql(factory.ConnectionString).Options;
        await using var context = new ScorecardDbContext(options, new OwnerOf(organization), TimeProvider.System);
        var tracked = await context.ExpenseCategories.SingleAsync(c => c.Id == id, Ct);
        await factory.AddExpenseAsync(organization, id, 10m, "2026-12-01", paidOn: "2026-12-01");
        context.ExpenseCategories.Remove(tracked);

        var error = await Should.ThrowAsync<BusinessException>(() => context.SaveChangesAsync(Ct));

        error.Message.ShouldBe("Bu kategori giderlerde kullanıldığı için silinemez.");
    }

    [Fact]
    public async Task AC11_UnusedCategory_IsDeleted_AndGone()
    {
        var organization = await factory.StartAsync("cat-delete");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var category = await owner.PostCategoryAsync("Geçici").ExpectAsync(HttpStatusCode.Created);

        var deleted = await owner.DeleteCategoryAsync(category.GetProperty("id").GetGuid(), category.GetProperty("version").GetUInt32());

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await owner.GetCategoriesAsync()).EnumerateArray().Select(c => c.GetProperty("name").GetString()).ShouldNotContain("Geçici");
        (await owner.DeleteCategoryAsync(category.GetProperty("id").GetGuid(), category.GetProperty("version").GetUInt32())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AC11_WriteWithoutAVersion_Is400()
    {
        var organization = await factory.StartAsync("cat-version-required");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await owner.CategoryNamedAsync("Kira");

        var delete = await owner.DeleteCategoryAsync(kira.GetProperty("id").GetGuid(), null);
        var rename = await owner.PutAsJsonAsync($"/api/expense-categories/{kira.GetProperty("id").GetGuid()}", new { name = "Yeni ad" }, Ct);

        delete.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await delete.FieldErrorsAsync()).ShouldContainKey("Version");
        rename.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await rename.FieldErrorsAsync()).ShouldContainKey("Version");
    }

    private sealed class OwnerOf(CompanyScorecard.Integration.Tests.Infrastructure.TestOrganization organization) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public Guid? UserId => organization.OwnerId;

        public Guid? OrganizationId => organization.Id;

        public Role? Role => Domain.Enums.Role.Owner;

        public int? AccessVersion => 1;
    }

    [Fact]
    public async Task AC11_RenameShowsOnOldExpenses()
    {
        var organization = await factory.StartAsync("cat-rename-shows");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await owner.CategoryNamedAsync("Kira");
        var expense = await owner.CreateExpenseAsync(Body(kira.IdOf(), 100m));
        expense.GetProperty("categoryName").GetString().ShouldBe("Kira");

        await owner.RenameCategoryAsync(kira.IdOf(), "Ofis kirası", kira.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        (await owner.GetExpenseAsync(expense.IdOf()).ExpectAsync(HttpStatusCode.OK)).GetProperty("categoryName").GetString().ShouldBe("Ofis kirası");
        var list = await owner.GetExpenseListAsync();
        list.GetProperty("items").EnumerateArray().Single().GetProperty("categoryName").GetString().ShouldBe("Ofis kirası");
        list.GetProperty("totals").GetProperty("byCategory").EnumerateArray().Single().GetProperty("name").GetString().ShouldBe("Ofis kirası");
    }

    [Fact]
    public async Task AC11_NoCategory_ExpenseCannotBeSaved()
    {
        var organization = await factory.StartAsync("cat-none");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var all = await owner.GetCategoriesAsync();
        foreach (var category in all.EnumerateArray())
        {
            (await owner.DeleteCategoryAsync(category.IdOf(), category.VersionOf())).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await owner.GetCategoriesAsync()).GetArrayLength().ShouldBe(0);
        var refused = await owner.PostExpenseAsync(Body(kira));
        var withoutId = await owner.PostExpenseAsync(Body(kira).With("categoryId", null));

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.FieldErrorsAsync()).ShouldContainKey("CategoryId");
        (await withoutId.FieldErrorsAsync()).ShouldContainKey("CategoryId");
        (await factory.ExpenseCountAsync(organization)).ShouldBe(0);
    }
}
