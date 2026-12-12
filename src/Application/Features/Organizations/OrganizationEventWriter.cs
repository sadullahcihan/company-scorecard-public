using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Features.Organizations;

/// <summary>
/// Appends the event log entry of one organization profile change (BR-14, spec 0011 requirement 7): <c>EntityType</c> "Organization",
/// <c>EntityId</c> the organization, the caller as actor, and the JSON <c>Payload</c> <c>{"old":…,"new":…}</c> (names as strings,
/// the fiscal-year start as numbers). <c>Detail</c> stays null; no e-mail address is ever written. It is saved with the change itself
/// (same transaction), so a failed save leaves no entry and a saved change always has one.
/// </summary>
public sealed class OrganizationEventWriter(IEventLogRepository eventLogRepository, ICurrentUser currentUser)
{
    public const string EntityType = "Organization";

    public Task WriteAsync(Guid organizationId, OrganizationProfileChange change, CancellationToken cancellationToken) =>
        eventLogRepository.AddAsync(
            new EventLog
            {
                EntityType = EntityType,
                EntityId = organizationId,
                Event = change.Event.ToString(),
                ActorUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
                Detail = null,
                Payload = BuildPayload(change.Old, change.New),
            },
            cancellationToken);

    public static string BuildPayload(object oldValue, object newValue)
    {
        using var stream = new MemoryStream();
        var options = new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        using (var writer = new Utf8JsonWriter(stream, options))
        {
            writer.WriteStartObject();
            Write(writer, "old", oldValue);
            Write(writer, "new", newValue);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Write(Utf8JsonWriter writer, string property, object value)
    {
        switch (value)
        {
            case int number:
                writer.WriteNumber(property, number);
                break;
            default:
                writer.WriteString(property, (string)value);
                break;
        }
    }
}
