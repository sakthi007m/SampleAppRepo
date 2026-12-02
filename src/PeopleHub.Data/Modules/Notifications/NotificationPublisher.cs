using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PeopleHub.Data.Modules.Notifications;

/// <summary>
/// Fire-and-forget entry point for other modules. It never throws into the caller: the notification is saved with
/// its own DbContext (separate SaveChanges, so the caller's unit of work is untouched) and every failure is logged.
/// </summary>
public interface INotificationPublisher
{
    /// <summary>Returns true when the in-app notification was stored; false when it was dropped (failure) or the recipient turned in-app off.</summary>
    Task<bool> PublishAsync(NotificationRequest request, CancellationToken cancellationToken = default);
}

public sealed class NotificationPublisher : INotificationPublisher
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEnumerable<INotificationChannel> _channels;
    private readonly ILogger<NotificationPublisher> _logger;

    public NotificationPublisher(
        IServiceScopeFactory scopeFactory,
        IEnumerable<INotificationChannel> channels,
        ILogger<NotificationPublisher> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _channels = channels ?? throw new ArgumentNullException(nameof(channels));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<bool> PublishAsync(NotificationRequest request, CancellationToken cancellationToken = default)
    {
        NotificationDto? stored = null;
        NotificationPreferenceDto preference;
        try
        {
            if (request is null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            NotificationPayloadSanitizer.Result payload = NotificationPayloadSanitizer.Sanitize(request.Payload);
            if (payload.RemovedKeys.Count > 0)
            {
                _logger.LogWarning("Notification payload keys {Keys} look confidential and were removed.", payload.RemovedKeys);
            }

            await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
            preference = await scope.ServiceProvider.GetRequiredService<INotificationPreferenceService>()
                .ResolveAsync(request.RecipientId, request.Type?.Trim() ?? string.Empty, cancellationToken);
            if (preference.InAppEnabled)
            {
                stored = await scope.ServiceProvider.GetRequiredService<INotificationService>().CreateAsync(request, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Notification '{Type}' for employee {RecipientId} could not be stored and was dropped.",
                request?.Type, request?.RecipientId);
            return false;
        }

        // When the recipient turned in-app off, email/push can still be wanted; there is no stored row to reference then.
        var delivery = new NotificationDelivery(
            stored?.Id ?? Guid.Empty, request.RecipientId, request.Type.Trim(), request.Title.Trim(), request.Message);
        foreach (INotificationChannel channel in _channels)
        {
            bool enabled = channel.Kind switch
            {
                NotificationChannelKind.InApp => preference.InAppEnabled,
                NotificationChannelKind.Email => preference.EmailEnabled,
                NotificationChannelKind.Push => preference.PushEnabled,
                _ => false,
            };
            if (!enabled)
            {
                continue;
            }
            try
            {
                await channel.DeliverAsync(delivery, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Notification {NotificationId} failed on channel '{Channel}'.", delivery.NotificationId, channel.Name);
            }
        }
        return stored is not null;
    }
}
