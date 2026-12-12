namespace CompanyScorecard.Application.Features.Customers.Dtos;

/// <summary>
/// A customer as the API returns it. The organization id is never exposed. <see cref="Tags"/> is last
/// and optional so the 0005 constructor shape stays valid; the mapper always fills it.
/// </summary>
public sealed record CustomerResponse(
    Guid Id,
    string Title,
    string? Contact,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<string>? Tags = null);
