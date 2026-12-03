namespace PeopleHub.Data.Entities;

/// <summary>A tenant's subscription to one domain event type (or "*" for every event). Delivered
/// with an HMAC-SHA256 signature computed from Secret so the receiver can verify authenticity.</summary>
public class WebhookSubscription : AuditableEntity
{
    public string EventType { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Secret { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}

/// <summary>One delivery attempt's outcome. Not itself retried - a persisted outbox with retry is
/// future hardening, not built here (see docs/roadmap-and-risks.md).</summary>
public class WebhookDeliveryLog : Entity
{
    public Guid SubscriptionId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public bool Success { get; set; }
    public int? StatusCode { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset AttemptedAt { get; set; }
}
