using System.Text.Json;
using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Domain.Enums;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>AC-12: the event log payload carries the old and the new values and the past-period flag.</summary>
[Trait("Category", "Unit")]
public class ExpenseSnapshotTests
{
    private static readonly Guid _category = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _job = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ExpenseSnapshot Paid() =>
        new(new DateOnly(2026, 12, 5), 7_820m, _category, "Marmara Akaryakıt", "Saha ziyareti akaryakıt", _job, PaymentStatus.Paid, new DateOnly(2026, 12, 5), null);

    private static ExpenseSnapshot ToPay() =>
        Paid() with { PaymentStatus = PaymentStatus.ToPay, PaidOn = null, DueOn = new DateOnly(2026, 12, 20), Supplier = null, Note = null, JobId = null };

    [Fact]
    public void AC12_Payload_OfAnEdit_HasOldNewAndTheFlag()
    {
        using var document = JsonDocument.Parse(ExpensePayload.Build(Paid(), ToPay(), true));
        var root = document.RootElement;

        root.GetProperty("pastPeriodEdit").GetBoolean().ShouldBeTrue();
        var oldValues = root.GetProperty("old");
        oldValues.GetProperty("expenseDate").GetString().ShouldBe("2026-12-05");
        oldValues.GetProperty("amount").GetDecimal().ShouldBe(7_820m);
        oldValues.GetProperty("categoryId").GetGuid().ShouldBe(_category);
        oldValues.GetProperty("supplier").GetString().ShouldBe("Marmara Akaryakıt");
        oldValues.GetProperty("note").GetString().ShouldBe("Saha ziyareti akaryakıt");
        oldValues.GetProperty("jobId").GetGuid().ShouldBe(_job);
        oldValues.GetProperty("paymentStatus").GetString().ShouldBe("PAID");
        oldValues.GetProperty("paidOn").GetString().ShouldBe("2026-12-05");
        oldValues.GetProperty("dueOn").ValueKind.ShouldBe(JsonValueKind.Null);

        var newValues = root.GetProperty("new");
        newValues.GetProperty("paymentStatus").GetString().ShouldBe("TO_PAY");
        newValues.GetProperty("paidOn").ValueKind.ShouldBe(JsonValueKind.Null);
        newValues.GetProperty("dueOn").GetString().ShouldBe("2026-12-20");
        newValues.GetProperty("supplier").ValueKind.ShouldBe(JsonValueKind.Null);
        newValues.GetProperty("jobId").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public void AC12_Payload_OfACreate_HasNoOld()
    {
        using var document = JsonDocument.Parse(ExpensePayload.Build(null, Paid(), false));

        document.RootElement.GetProperty("old").ValueKind.ShouldBe(JsonValueKind.Null);
        document.RootElement.GetProperty("new").ValueKind.ShouldBe(JsonValueKind.Object);
        document.RootElement.GetProperty("pastPeriodEdit").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public void AC12_DeleteKeepsDeletedValues()
    {
        using var document = JsonDocument.Parse(ExpensePayload.Build(Paid(), null, false));

        document.RootElement.GetProperty("new").ValueKind.ShouldBe(JsonValueKind.Null);
        document.RootElement.GetProperty("old").GetProperty("amount").GetDecimal().ShouldBe(7_820m);
        document.RootElement.GetProperty("old").GetProperty("note").GetString().ShouldBe("Saha ziyareti akaryakıt");
    }

    [Fact]
    public void AC12_Payload_IsDeterministic_AndKeepsTurkishTextReadable()
    {
        var first = ExpensePayload.Build(Paid(), ToPay(), false);

        first.ShouldBe(ExpensePayload.Build(Paid(), ToPay(), false));
        first.ShouldContain("Marmara Akaryakıt");
    }
}
