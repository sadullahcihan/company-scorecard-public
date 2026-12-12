using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-4 (spec 0010 requirement 3): marking paid, editing Ödendi back to Ödenecek, edits change the same record. Today is 2026-12-07.</summary>
[Trait("Category", "Integration")]
public class ExpensePaymentTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC4_MarkPaid_SetsPaidOn_RefusesFuture()
    {
        var organization = await factory.StartAsync("pay-mark");
        var finance = await factory.SignedInAsync(organization.FinanceEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var created = await finance.CreateExpenseAsync(ToPayBody(kira, 5000m, "2026-12-01", "2026-12-20"));

        var future = await finance.PayExpenseAsync(created.IdOf(), "2026-12-08", created.VersionOf());
        var missing = await finance.PostAsJsonAsync($"/api/expenses/{created.IdOf()}/pay", new { version = created.VersionOf() }, Ct);

        (await future.FieldErrorsAsync())["PaidOn"].ShouldBe([ExpensesMessages.PaidOnInFuture]);
        (await missing.FieldErrorsAsync())["PaidOn"].ShouldBe([ExpensesMessages.PaidOnRequired]);

        var paid = await finance.PayExpenseAsync(created.IdOf(), "2026-12-07", created.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        paid.IdOf().ShouldBe(created.IdOf());
        paid.GetProperty("paymentStatus").GetString().ShouldBe("PAID");
        paid.GetProperty("paidOn").GetString().ShouldBe("2026-12-07");
        paid.GetProperty("dueOn").ValueKind.ShouldBe(JsonValueKind.Null);
        paid.GetProperty("amount").GetRawText().ShouldBe("5000.00");
        paid.VersionOf().ShouldNotBe(created.VersionOf());
    }

    [Fact]
    public async Task AC4_MarkPaid_TurnsAnOverdueExpenseIntoPaid_AndPayingTwiceIsRefused()
    {
        var organization = await factory.StartAsync("pay-overdue");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var id = await factory.AddExpenseAsync(organization, kira, 700m, "2026-11-01", "TO_PAY", dueOn: "2026-11-15");
        var overdue = await owner.GetExpenseAsync(id).ExpectAsync(HttpStatusCode.OK);
        overdue.GetProperty("isOverdue").GetBoolean().ShouldBeTrue();

        var paid = await owner.PayExpenseAsync(id, "2026-12-01", overdue.VersionOf()).ExpectAsync(HttpStatusCode.OK);
        var again = await owner.PayExpenseAsync(id, "2026-12-02", paid.VersionOf());

        paid.GetProperty("isOverdue").GetBoolean().ShouldBeFalse();
        paid.GetProperty("paidOn").GetString().ShouldBe("2026-12-01");
        await again.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        (await again.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe(ExpensesMessages.AlreadyPaid);
    }

    [Fact]
    public async Task AC4_EditPaidBackToToPay_ClearsPaidOnAndNeedsDueOn()
    {
        var organization = await factory.StartAsync("pay-back");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var created = await owner.CreateExpenseAsync(Body(kira, 900m, "2026-12-01", "PAID", "2026-12-02"));

        var withoutDue = await owner.PutExpenseAsync(created.IdOf(), ToPayBody(kira, 900m, "2026-12-01").With("dueOn", null), created.VersionOf());
        var back = await owner.PutExpenseAsync(created.IdOf(), ToPayBody(kira, 900m, "2026-12-01", "2026-12-30"), created.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        (await withoutDue.FieldErrorsAsync())["DueOn"].ShouldBe([ExpensesMessages.DueOnRequired]);
        back.GetProperty("paymentStatus").GetString().ShouldBe("TO_PAY");
        back.GetProperty("paidOn").ValueKind.ShouldBe(JsonValueKind.Null);
        back.GetProperty("dueOn").GetString().ShouldBe("2026-12-30");
        var stored = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == created.IdOf(), Ct));
        stored.PaidOn.ShouldBeNull();
    }

    [Fact]
    public async Task AC4_EditsChangeTheSameRecord()
    {
        var organization = await factory.StartAsync("pay-same-record");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var malzeme = await factory.CategoryIdAsync(organization, "Malzeme");
        var created = await owner.CreateExpenseAsync(Body(kira, 100m, supplier: "Eski"));

        var edited = await owner.PutExpenseAsync(created.IdOf(), Body(malzeme, 250.75m, "2026-12-02", "PAID", "2026-12-03", supplier: "Yeni", note: "düzeltildi"), created.VersionOf()).ExpectAsync(HttpStatusCode.OK);

        edited.IdOf().ShouldBe(created.IdOf());
        edited.GetProperty("amount").GetRawText().ShouldBe("250.75");
        edited.GetProperty("categoryName").GetString().ShouldBe("Malzeme");
        edited.GetProperty("supplier").GetString().ShouldBe("Yeni");
        (await factory.ExpenseCountAsync(organization)).ShouldBe(1);
        (await owner.GetExpenseListAsync()).GetProperty("count").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC4_AnExpenseThatDoesNotExist_IsNotFound_OnEditAndPay()
    {
        var organization = await factory.StartAsync("pay-missing");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        (await owner.PutExpenseAsync(Guid.NewGuid(), Body(kira), 1)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await owner.PayExpenseAsync(Guid.NewGuid(), "2026-12-01", 1)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
