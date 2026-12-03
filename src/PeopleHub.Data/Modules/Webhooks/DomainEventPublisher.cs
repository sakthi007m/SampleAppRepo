using System.Text.Json;
using Microsoft.Extensions.Logging;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data.Modules.Webhooks;

/// <summary>
/// Fire-and-forget entry point for other modules to raise a domain event (e.g. "expense.approved").
/// Mirrors INotificationPublisher's "never throws into the caller" contract, but enqueues to an
/// in-memory channel for a background worker to deliver instead of writing synchronously -
/// webhook delivery is an outbound HTTP call to a third party, which should never block the
/// request that raised the event.
/// </summary>
public interface IDomainEventPublisher
{
    Task PublishAsync(string eventType, object payload, CancellationToken cancellationToken = default);
}

public sealed class DomainEventPublisher : IDomainEventPublisher
{
    private readonly WebhookChannel _channel;
    private readonly ICurrentTenantService _currentTenant;
    private readonly ILogger<DomainEventPublisher> _logger;

    public DomainEventPublisher(WebhookChannel channel, ICurrentTenantService currentTenant, ILogger<DomainEventPublisher> logger)
    {
        _channel = channel ?? throw new ArgumentNullException(nameof(channel));
        _currentTenant = currentTenant ?? throw new ArgumentNullException(nameof(currentTenant));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task PublishAsync(string eventType, object payload, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(eventType))
            {
                throw new ArgumentException("eventType is required.", nameof(eventType));
            }
            string json = JsonSerializer.Serialize(payload);
            var message = new WebhookEventMessage(_currentTenant.TenantId ?? Guid.Empty, eventType, json, DateTimeOffset.UtcNow);
            if (!_channel.Writer.TryWrite(message))
            {
                _logger.LogWarning("Webhook event '{EventType}' dropped: delivery queue is full.", eventType);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Webhook event '{EventType}' could not be queued.", eventType);
        }
        return Task.CompletedTask;
    }
}
