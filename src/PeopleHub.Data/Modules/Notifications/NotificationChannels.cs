using Microsoft.Extensions.Logging;

namespace PeopleHub.Data.Modules.Notifications;

/// <summary>Which recipient preference switch gates a channel.</summary>
public enum NotificationChannelKind
{
    InApp,
    Email,
    Push,
}

/// <summary>Delivery channel for a notification (email, push, ...). Implementations must be thread-safe.</summary>
public interface INotificationChannel
{
    string Name { get; }

    /// <summary>The preference switch that must be on for this channel to receive a notification. Defaults to Email.</summary>
    NotificationChannelKind Kind => NotificationChannelKind.Email;

    Task DeliverAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default);
}

/// <summary>Stub channel that only logs. It mirrors the in-app notification, so it follows the in-app switch.</summary>
public sealed class LoggingNotificationChannel : INotificationChannel
{
    private readonly ILogger<LoggingNotificationChannel> _logger;

    public LoggingNotificationChannel(ILogger<LoggingNotificationChannel> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string Name => "log";

    public NotificationChannelKind Kind => NotificationChannelKind.InApp;

    public Task DeliverAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Notification {NotificationId} ({Type}) for employee {RecipientId} delivered to log channel.",
            delivery.NotificationId, delivery.Type, delivery.RecipientId);
        return Task.CompletedTask;
    }
}
