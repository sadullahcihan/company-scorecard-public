namespace CompanyScorecard.Domain.Common;

/// <summary>
/// Base of every persisted entity. Kept free of framework types (forbidden dependency 1):
/// the NArchitecture.Core.Persistence base entity brings EF Core and DateTime timestamps.
/// Timestamps are UTC <see cref="DateTimeOffset"/> (T-1), set by Persistence from TimeProvider.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
}
