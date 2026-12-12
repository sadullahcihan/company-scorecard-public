using System.Text.Json;

namespace CompanyScorecard.WebAPI.Endpoints;

/// <summary>
/// Job write bodies. Deliberately no organization id (it comes from the token); an unknown field in a body is ignored.
/// <c>Amount</c> is a raw JSON value so "not a number" reaches the validator (see <see cref="JsonNumber"/>).
/// </summary>
public sealed record PlanItemRequest(Guid? Id, string? Name, string? Type, DateOnly? ExpectedDate, JsonElement Amount);

public sealed record SavePlanRequest(PlanItemRequest?[]? Items, uint? Version);

public sealed record RecordInvoiceRequest(string? Number, DateOnly? InvoiceDate, JsonElement Amount, uint? Version);

public sealed record RecordCollectionRequest(DateOnly? Date, JsonElement Amount, string? Note, uint? Version);

public sealed record CancelRequest(string? Reason, uint? Version);

public sealed record ChangePaymentTermRequest(int? Days, uint? Version);
