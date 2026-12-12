using System.Net;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-2 (spec 0010 requirements 1 and 3): invalid input is a 400 with one message per field; the boundary values are accepted. Today is 2026-12-07.</summary>
[Trait("Category", "Integration")]
public class ExpenseValidationTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    public static TheoryData<string, string, object?, string, string> InvalidFields() => new()
    {
        { "amount missing", "amount", null, "Amount", ExpensesMessages.AmountInvalid },
        { "amount not a number", "amount", "yüz bin", "Amount", ExpensesMessages.AmountInvalid },
        { "amount zero", "amount", 0, "Amount", ExpensesMessages.AmountMustBePositive },
        { "amount negative", "amount", -5, "Amount", ExpensesMessages.AmountMustBePositive },
        { "amount over the maximum", "amount", 1000000000, "Amount", ExpensesMessages.AmountTooLarge },
        { "amount three decimals", "amount", 10.001m, "Amount", ExpensesMessages.AmountTooManyDecimals },
        { "date missing", "expenseDate", null, "ExpenseDate", ExpensesMessages.ExpenseDateRequired },
        { "date tomorrow", "expenseDate", "2026-12-08", "ExpenseDate", ExpensesMessages.ExpenseDateInFuture },
        { "date before 2020", "expenseDate", "2019-12-31", "ExpenseDate", ExpensesMessages.ExpenseDateTooOld },
        { "category missing", "categoryId", null, "CategoryId", ExpensesMessages.CategoryRequired },
        { "category unknown", "categoryId", "00000000-0000-4000-8000-00000000abcd", "CategoryId", ExpensesMessages.CategoryNotFound },
        { "status unknown", "paymentStatus", "BOGUS", "PaymentStatus", ExpensesMessages.PaymentStatusInvalid },
        { "status missing", "paymentStatus", null, "PaymentStatus", ExpensesMessages.PaymentStatusInvalid },
        { "paid without a payment date", "paidOn", null, "PaidOn", ExpensesMessages.PaidOnRequired },
        { "paid with a future payment date", "paidOn", "2026-12-08", "PaidOn", ExpensesMessages.PaidOnInFuture },
        { "supplier over 120", "supplier", new string('s', 121), "Supplier", ExpensesMessages.SupplierTooLong },
        { "note over 500", "note", new string('n', 501), "Note", ExpensesMessages.NoteTooLong },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task AC2_InvalidInput_Returns400WithMessagePerField(string _, string field, object? value, string property, string message)
    {
        var organization = await factory.StartAsync("validation-" + Guid.NewGuid().ToString("N")[..6]);
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var response = await owner.PostExpenseAsync(Body(kira).With(field, value));

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        var errors = await response.FieldErrorsAsync();
        errors[property].ShouldBe([message]);
        errors.Count.ShouldBe(1, string.Join(", ", errors.Keys));
        (await factory.ExpenseCountAsync(organization)).ShouldBe(0);
    }

    [Fact]
    public async Task AC2_ToPayWithoutADueDate_OrDueBeforeTheExpenseDate_IsRefused()
    {
        var organization = await factory.StartAsync("validation-due");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var missing = await owner.PostExpenseAsync(ToPayBody(kira).With("dueOn", null));
        var before = await owner.PostExpenseAsync(ToPayBody(kira, expenseDate: "2026-12-03", dueOn: "2026-12-02"));
        var sameDay = await owner.PostExpenseAsync(ToPayBody(kira, expenseDate: "2026-12-03", dueOn: "2026-12-03"));

        (await missing.FieldErrorsAsync())["DueOn"].ShouldBe([ExpensesMessages.DueOnRequired]);
        (await before.FieldErrorsAsync())["DueOn"].ShouldBe([ExpensesMessages.DueOnBeforeExpenseDate]);
        sameDay.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AC2_SeveralInvalidFields_AreReportedTogether_ShapeFirst_ThenTheOnesThatNeedTodayOrTheDatabase()
    {
        var organization = await factory.StartAsync("validation-many");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        // Shape errors (the validator) come together...
        var shape = await owner.PostExpenseAsync(Body(kira, amount: 0m).With("note", new string('n', 501)));
        (await shape.FieldErrorsAsync()).Keys.Order().ShouldBe(["Amount", "Note"]);

        // ...and, once the shape is right, the rules that need today and the category come together too.
        var rules = await owner.PostExpenseAsync(Body(kira).With("expenseDate", "2026-12-08").With("paidOn", "2026-12-09").With("categoryId", Guid.NewGuid()));
        (await rules.FieldErrorsAsync()).Keys.Order().ShouldBe(["CategoryId", "ExpenseDate", "PaidOn"]);
    }

    [Fact]
    public async Task AC2_CategoryOfAnotherOrganization_IsRefusedAsNotFoundOnTheCategoryField()
    {
        var a = await factory.StartAsync("validation-foreign-a");
        var b = await factory.CreateOrganizationAsync("validation-foreign-b");
        var ownerA = await factory.SignedInAsync(a.OwnerEmail);
        var kiraOfB = await factory.CategoryIdAsync(b, "Kira");

        var response = await ownerA.PostExpenseAsync(Body(kiraOfB));

        (await response.FieldErrorsAsync())["CategoryId"].ShouldBe([ExpensesMessages.CategoryNotFound]);
    }

    [Fact]
    public async Task AC2_BoundaryValues_AreAccepted()
    {
        var organization = await factory.StartAsync("validation-boundary");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var smallest = await owner.CreateExpenseAsync(Body(kira, 0.01m));
        var largest = await owner.CreateExpenseAsync(Body(kira, 999_999_999.99m));
        var today = await owner.CreateExpenseAsync(Body(kira, expenseDate: "2026-12-07", paidOn: "2026-12-07"));
        var earliest = await owner.CreateExpenseAsync(Body(kira, expenseDate: "2020-01-01", paidOn: "2020-01-01"));
        var longest = await owner.CreateExpenseAsync(Body(kira, supplier: new string('s', 120), note: new string('n', 500)));

        smallest.GetProperty("amount").GetRawText().ShouldBe("0.01");
        largest.GetProperty("amount").GetRawText().ShouldBe("999999999.99");
        today.GetProperty("expenseDate").GetString().ShouldBe("2026-12-07");
        earliest.GetProperty("expenseDate").GetString().ShouldBe("2020-01-01");
        longest.GetProperty("supplier").GetString()!.Length.ShouldBe(120);
        var stored = await factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().Where(e => e.OrganizationId == organization.Id).Select(e => e.Amount).ToListAsync(Ct));
        stored.ShouldContain(0.01m);
        stored.ShouldContain(999_999_999.99m);
    }

    [Fact]
    public async Task AC2_PaymentDateToday_IsAccepted_AndAnExpenseDateInTheFutureOfTheOrganizationClockIsNot()
    {
        // The clock is the organization's: 23:30 UTC on 7 Dec is already 8 Dec 02:30 in Istanbul, so "today" is the 8th.
        var organization = await factory.StartAsync("validation-clock");
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.Zero));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");

        var onTheLocalDay = await owner.PostExpenseAsync(Body(kira, expenseDate: "2026-12-08", paidOn: "2026-12-08"));
        var afterIt = await owner.PostExpenseAsync(Body(kira, expenseDate: "2026-12-09", paidOn: "2026-12-08"));

        onTheLocalDay.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await afterIt.FieldErrorsAsync()).ShouldContainKey("ExpenseDate");
    }
}
