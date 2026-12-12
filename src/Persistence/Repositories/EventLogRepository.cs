using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Repositories;

/// <summary>Add and read only: the event log has no update or delete path (BR-14, AC-9).</summary>
public class EventLogRepository(ScorecardDbContext context) : IEventLogRepository
{
    public async Task AddAsync(EventLog entry, CancellationToken cancellationToken) =>
        await context.EventLogs.AddAsync(entry, cancellationToken);

    public async Task<IReadOnlyList<EventView>> GetLatestAsync(string entityType, Guid entityId, int count, CancellationToken cancellationToken) =>
        await (from entry in context.EventLogs.AsNoTracking()
               join actor in context.Users on entry.ActorUserId equals (Guid?)actor.Id into actors
               from user in actors.DefaultIfEmpty()
               where entry.EntityType == entityType && entry.EntityId == entityId
               orderby entry.CreatedAt descending, entry.Id descending
               select new EventView(entry, user.FullName))
            .Take(count)
            .ToListAsync(cancellationToken);
}
