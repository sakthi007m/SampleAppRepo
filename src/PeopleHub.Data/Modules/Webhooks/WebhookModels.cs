using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Webhooks;

/// <summary>One domain event queued for delivery. TenantId is captured at publish time (inside the
/// originating request's ambient tenant context) because the background delivery worker runs
/// outside any request and cannot resolve it from HttpContext.</summary>
public sealed record WebhookEventMessage(Guid TenantId, string EventType, string PayloadJson, DateTimeOffset OccurredAt);

public sealed record WebhookSubscriptionDto(Guid Id, string EventType, string Url, string MaskedSecret, bool IsEnabled);

public sealed record WebhookSubscriptionInput(string EventType, string Url, bool IsEnabled);

/// <summary>Returned only once, at creation - the only time the full secret is ever sent back.</summary>
public sealed record WebhookSubscriptionCreated(Guid Id, string EventType, string Url, string Secret, bool IsEnabled);

public sealed record WebhookDeliveryLogDto(Guid Id, string EventType, bool Success, int? StatusCode, string? Error, DateTimeOffset AttemptedAt);

/// <summary>The target URL is not a valid absolute http(s) address (maps to 400).</summary>
public class InvalidWebhookUrlException : PeopleHubDomainException
{
    public InvalidWebhookUrlException(string url) : base($"'{url}' is not a valid absolute http(s) URL.") { }
}
