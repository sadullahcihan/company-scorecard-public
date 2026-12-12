using System.Text;
using System.Text.Json;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Targets;

/// <summary>
/// Appends the event log entry of one changed target month (BR-11, BR-14, spec 0016 requirement 6; plan R1): <c>EntityType</c> "Target",
/// <c>EntityId</c> the year's header, <c>Detail</c> <c>month=YYYY-MM</c>, and the JSON <c>Payload</c> <c>{"old":…,"new":…}</c> (whole liras
/// as numbers, null for "no target"). The caller is the actor. It is saved with the change itself (same transaction), so a failed save
/// leaves no entry and a saved change always has one; one save is one <c>SaveChanges</c>, so its entries share one time.
/// </summary>
public sealed class TargetEventWriter(IEventLogRepository eventLogRepository, ICurrentUser currentUser)
{
    public const string EntityType = "Target";
    public const string DetailPrefix = "month=";

    public static string DetailOf(int year, int month) => $"{DetailPrefix}{year:D4}-{month:D2}";

    public Task WriteAsync(Guid targetYearId, int year, int month, TargetEventType type, decimal? oldAmount, decimal? newAmount, CancellationToken cancellationToken) =>
        eventLogRepository.AddAsync(
            new EventLog
            {
                EntityType = EntityType,
                EntityId = targetYearId,
                Event = type.ToString(),
                ActorUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
                Detail = DetailOf(year, month),
                Payload = BuildPayload(oldAmount, newAmount),
            },
            cancellationToken);

    public static string BuildPayload(decimal? oldAmount, decimal? newAmount)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            Write(writer, "old", oldAmount);
            Write(writer, "new", newAmount);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Write(Utf8JsonWriter writer, string property, decimal? value)
    {
        if (value is { } amount)
        {
            writer.WriteNumber(property, (long)amount);
        }
        else
        {
            writer.WriteNull(property);
        }
    }
}
