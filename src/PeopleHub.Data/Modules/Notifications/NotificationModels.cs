using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Notifications;

/// <summary>Input for creating one in-app notification. Payload values must be non-confidential identifiers or labels.</summary>
public sealed record NotificationRequest(
    Guid RecipientId,
    string Type,
    string Title,
    string? Message = null,
    IReadOnlyDictionary<string, object?>? Payload = null);

public sealed record NotificationDto(
    Guid Id,
    Guid RecipientId,
    string Type,
    string Title,
    string? Message,
    bool IsRead,
    DateTimeOffset? ReadAt,
    string? Payload,
    DateTimeOffset CreatedAt);

/// <summary>A persisted notification handed to delivery channels (email, push, ...).</summary>
public sealed record NotificationDelivery(Guid NotificationId, Guid RecipientId, string Type, string Title, string? Message);

/// <summary>Notification input violates a business rule (type/title/message length, empty values).</summary>
public class InvalidNotificationException : PeopleHubDomainException
{
    public InvalidNotificationException(string message) : base(message) { }
}
