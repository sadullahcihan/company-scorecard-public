using System.Text.Json;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>
/// Expense write bodies. Deliberately no organization id (it comes from the token); an unknown field is ignored.
/// <c>Amount</c> is a raw JSON value so "not a number" reaches the validator (see <see cref="JsonNumber"/>).
/// </summary>
public sealed record ExpenseWriteRequest(
    DateOnly? ExpenseDate,
    JsonElement Amount,
    Guid? CategoryId,
    string? Supplier,
    string? Note,
    Guid? JobId,
    string? PaymentStatus,
    DateOnly? PaidOn,
    DateOnly? DueOn);

public sealed record UpdateExpenseRequest(
    DateOnly? ExpenseDate,
    JsonElement Amount,
    Guid? CategoryId,
    string? Supplier,
    string? Note,
    Guid? JobId,
    string? PaymentStatus,
    DateOnly? PaidOn,
    DateOnly? DueOn,
    uint? Version);

public sealed record MarkPaidRequest(DateOnly? PaidOn, uint? Version);

public sealed record CategoryCreateRequest(string? Name);

public sealed record CategoryRenameRequest(string? Name, uint? Version);
