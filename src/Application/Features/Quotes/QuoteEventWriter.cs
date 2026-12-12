using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Quotes;

/// <summary>Appends the event log entry of a quote status change or revision (BR-14, AC-9); the actor is the caller.</summary>
public sealed class QuoteEventWriter(IEventLogRepository eventLogRepository, ICurrentUser currentUser)
{
    public const string EntityType = "Quote";

    public Task WriteAsync(Quote quote, QuoteEventType type, string? detail, CancellationToken cancellationToken) =>
        eventLogRepository.AddAsync(
            new EventLog
            {
                EntityType = EntityType,
                EntityId = quote.Id,
                Event = type.ToString(),
                ActorUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
                Detail = detail,
            },
            cancellationToken);
}
