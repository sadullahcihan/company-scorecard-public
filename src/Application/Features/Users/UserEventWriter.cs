using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;

namespace CompanyScorecard.Application.Features.Users;

/// <summary>
/// Appends the event log entry of one user change (BR-14, spec 0012 requirement 11): <c>EntityType</c> "User", <c>EntityId</c> the affected user,
/// the caller as actor (also when the user changes their own account), and a JSON <c>Payload</c>: <c>{"name":…,"role":…}</c> for an addition,
/// <c>{"old":…,"new":…}</c> for a role change, none for a deactivation, a reactivation or a password change (spec 0017). Never an e-mail address, a password, a hash or a salt.
/// It is saved with the change itself (same transaction), so a failed save leaves no entry and a saved change always has one.
/// </summary>
public sealed class UserEventWriter(IEventLogRepository eventLogRepository, ICurrentUser currentUser)
{
    public const string EntityType = "User";

    public Task WriteAddedAsync(Guid userId, string name, Role role, CancellationToken cancellationToken) =>
        WriteAsync(userId, UserEventType.Added, Build(writer =>
        {
            writer.WriteString("name", name);
            writer.WriteString("role", role.ToString());
        }), cancellationToken);

    public Task WriteRoleChangedAsync(Guid userId, Role oldRole, Role newRole, CancellationToken cancellationToken) =>
        WriteAsync(userId, UserEventType.RoleChanged, Build(writer =>
        {
            writer.WriteString("old", oldRole.ToString());
            writer.WriteString("new", newRole.ToString());
        }), cancellationToken);

    public Task WriteStatusChangedAsync(Guid userId, UserEventType type, CancellationToken cancellationToken) =>
        WriteAsync(userId, type, null, cancellationToken);

    /// <summary>
    /// Spec 0017, requirement 15: the user's own password change (<see cref="UserEventType.PasswordChanged"/> or
    /// <see cref="UserEventType.InitialPasswordSet"/>), the user as actor and subject, no payload — nothing about the password, hash, salt or e-mail.
    /// </summary>
    public Task WritePasswordChangedAsync(Guid userId, UserEventType type, CancellationToken cancellationToken) =>
        type is UserEventType.PasswordChanged or UserEventType.InitialPasswordSet
            ? WriteAsync(userId, type, null, cancellationToken)
            : throw new ArgumentOutOfRangeException(nameof(type), type, "Not a password event.");

    /// <summary>Spec 0019, requirement 10: an Owner reset another user's password — the Owner as actor, the user as subject, no payload.</summary>
    public Task WritePasswordResetAsync(Guid userId, CancellationToken cancellationToken) =>
        WriteAsync(userId, UserEventType.PasswordReset, null, cancellationToken);

    private Task WriteAsync(Guid userId, UserEventType type, string? payload, CancellationToken cancellationToken) =>
        eventLogRepository.AddAsync(
            new EventLog
            {
                EntityType = EntityType,
                EntityId = userId,
                Event = type.ToString(),
                ActorUserId = currentUser.UserId ?? throw new InvalidOperationException("No signed-in user."),
                Detail = null,
                Payload = payload,
            },
            cancellationToken);

    private static string Build(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            write(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
