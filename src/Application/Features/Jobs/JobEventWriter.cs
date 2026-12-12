using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Jobs;

/// <summary>Appends the event log entry of a job change (BR-14, spec 0009 requirement 16); the actor is the caller.</summary>
public sealed class JobEventWriter(IEventLogRepository eventLogRepository, ICurrentUser currentUser)
{
    public const string EntityType = "Job";

    public Task WriteAsync(Guid jobId, JobEventType type, string? detail, CancellationToken cancellationToken) =>
        eventLogRepository.AddAsync(
            new EventLog
            {
                EntityType = EntityType,
                EntityId = jobId,
                Event = type.ToString(),
                ActorUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
                Detail = detail,
            },
            cancellationToken);
}
