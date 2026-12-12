using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Expenses;

/// <summary>
/// Appends the one event log entry of an expense or category change (BR-14, spec 0010 requirement 10): the entry carries the
/// short <c>Detail</c> and the JSON <c>Payload</c> with the old and new values; the actor is the caller. It is saved with the
/// change itself (same transaction), so a failed save leaves no entry and a saved change always has one.
/// </summary>
public sealed class ExpenseEventWriter(IEventLogRepository eventLogRepository, ICurrentUser currentUser)
{
    public const string ExpenseEntityType = "Expense";
    public const string CategoryEntityType = "Category";

    public Task WriteAsync(string entityType, Guid entityId, ExpenseEventType type, string? detail, string payload, CancellationToken cancellationToken) =>
        eventLogRepository.AddAsync(
            new EventLog
            {
                EntityType = entityType,
                EntityId = entityId,
                Event = type.ToString(),
                ActorUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
                Detail = detail,
                Payload = payload,
            },
            cancellationToken);
}
