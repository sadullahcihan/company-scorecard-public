using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-1 (spec 0010 requirements 1 to 3): an Owner or Finance user records an expense; it is stored as typed.</summary>
[Trait("Category", "Integration")]
public class ExpenseCreateTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC1_CreateGeneralExpense_AppearsAsGenelWithStoredAmount()
    {
        var organization = await factory.StartAsync("create-general");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var response = await finance.PostExpenseAsync(Body(kira, 148250.50m, "2026-12-03", "PAID", "2026-12-04", supplier: "Anka Otomasyon Ltd.", note: "PLC ve sürücü seti"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.ReadJsonAsync();
        response.Headers.Location!.ToString().ShouldEndWith($"/api/expenses/{created.IdOf()}");
        created.GetProperty("expenseDate").GetString().ShouldBe("2026-12-03");
        created.GetProperty("amount").GetRawText().ShouldBe("148250.50");
        created.GetProperty("categoryName").GetString().ShouldBe("Kira");
        created.GetProperty("supplier").GetString().ShouldBe("Anka Otomasyon Ltd.");
        created.GetProperty("note").GetString().ShouldBe("PLC ve sürücü seti");
        created.GetProperty("job").ValueKind.ShouldBe(JsonValueKind.Null);
        created.GetProperty("paymentStatus").GetString().ShouldBe("PAID");
        created.GetProperty("paidOn").GetString().ShouldBe("2026-12-04");
        created.GetProperty("dueOn").ValueKind.ShouldBe(JsonValueKind.Null);
        created.GetProperty("isOverdue").GetBoolean().ShouldBeFalse();

        // Stored exactly as typed, and listed as a general expense with its category.
        var stored = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == created.IdOf(), Ct));
        stored.Amount.ShouldBe(148250.50m);
        stored.OrganizationId.ShouldBe(organization.Id);
        stored.CreatedByUserId.ShouldBe(await factory.UserIdAsync(organization.FinanceEmail));
        var list = await finance.GetExpenseListAsync("period=month");
        var row = list.GetProperty("items").EnumerateArray().Single();
        row.IdOf().ShouldBe(created.IdOf());
        row.GetProperty("job").ValueKind.ShouldBe(JsonValueKind.Null);
        row.GetProperty("categoryName").GetString().ShouldBe("Kira");
    }

    [Fact]
    public async Task AC1_ToPayExpense_KeepsItsDueDate_AndOwnerMayCreateToo()
    {
        var organization = await factory.StartAsync("create-topay");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");

        var created = await owner.CreateExpenseAsync(ToPayBody(malzeme, 86500m, "2026-12-02", "2026-12-20"));

        created.GetProperty("paymentStatus").GetString().ShouldBe("TO_PAY");
        created.GetProperty("dueOn").GetString().ShouldBe("2026-12-20");
        created.GetProperty("paidOn").ValueKind.ShouldBe(JsonValueKind.Null);
        created.GetProperty("isOverdue").GetBoolean().ShouldBeFalse();
        created.GetProperty("overdueDays").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task AC1_SupplierAndNote_AreTrimmed_AndBlankBecomesNull()
    {
        var organization = await factory.StartAsync("create-trim");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var created = await owner.CreateExpenseAsync(Body(kira, supplier: "  Anka  ", note: "   "));

        created.GetProperty("supplier").GetString().ShouldBe("Anka");
        created.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task AC1_PaidWithADueDateSent_StoresNoDueDate_AndToPayWithAPaymentDateStoresNoPaymentDate()
    {
        // The database check ties the two dates to the status; the handler normalizes so a sloppy client cannot hit it.
        var organization = await factory.StartAsync("create-normalize");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var paid = await owner.CreateExpenseAsync(Body(kira).With("dueOn", "2026-12-31"));
        var toPay = await owner.CreateExpenseAsync(ToPayBody(kira).With("paidOn", "2026-12-01"));

        paid.GetProperty("dueOn").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("paidOn").GetString().ShouldBe("2026-12-01");
        toPay.GetProperty("paidOn").ValueKind.ShouldBe(JsonValueKind.Null);
        toPay.GetProperty("dueOn").GetString().ShouldBe("2026-12-20");
    }

    [Fact]
    public async Task AC1_UnknownBodyFields_AreIgnored_NoOrganizationFromTheBody()
    {
        var organization = await factory.StartAsync("create-ignore");
        var other = await factory.CreateOrganizationAsync("create-ignore-other");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var created = await owner.CreateExpenseAsync(Body(kira).With("organizationId", other.Id).With("createdByUserId", other.OwnerId));

        var stored = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == created.IdOf(), Ct));
        stored.OrganizationId.ShouldBe(organization.Id);
        stored.CreatedByUserId.ShouldBe(organization.OwnerId);
    }
}
