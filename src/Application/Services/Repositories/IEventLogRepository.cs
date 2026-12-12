using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.Repositories;

/// <summary>An event with the name of the user who caused it (null actor = "Sistem").</summary>
public sealed record EventView(EventLog Entry, string? ActorName);

/// <summary>The append-only event log (BR-14): add and read only — there is no update or delete.</summary>
public interface IEventLogRepository
{
    Task AddAsync(EventLog entry, CancellationToken cancellationToken);

    /// <summary>The latest entries of one entity, newest first.</summary>
    Task<IReadOnlyList<EventView>> GetLatestAsync(string entityType, Guid entityId, int count, CancellationToken cancellationToken);
}
