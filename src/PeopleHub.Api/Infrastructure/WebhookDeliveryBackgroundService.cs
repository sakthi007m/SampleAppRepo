using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Webhooks;

namespace PeopleHub.Api.Infrastructure;

/// <summary>
/// Consumes WebhookChannel (filled by IDomainEventPublisher) and POSTs each matching, enabled
/// subscription an HMAC-SHA256-signed payload, logging the outcome. One attempt per event, not
/// retried - a persisted outbox with retry is future hardening (see docs/roadmap-and-risks.md).
/// Every delivery runs in its own DI scope (its own PeopleHubDbContext), since this runs outside
/// any HTTP request and so outside the request's own scope.
/// </summary>
public sealed class WebhookDeliveryBackgroundService : BackgroundService
{
    private const string SignatureHeader = "X-PeopleHub-Signature";
    private const string EventHeader = "X-PeopleHub-Event";

    private readonly WebhookChannel _channel;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WebhookDeliveryBackgroundService> _logger;

    public WebhookDeliveryBackgroundService(
        WebhookChannel channel, IServiceScopeFactory scopeFactory, IHttpClientFactory httpClientFactory,
        ILogger<WebhookDeliveryBackgroundService> logger)
    {
        _channel = channel;
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (WebhookEventMessage message in _channel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await DeliverAsync(message, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Webhook delivery failed for event '{EventType}'.", message.EventType);
            }
        }
    }

    private async Task DeliverAsync(WebhookEventMessage message, CancellationToken ct)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleHubDbContext>();

        // The ambient tenant is unresolved here (no HTTP request), so the global query filter would
        // otherwise see nothing; IgnoreQueryFilters + an explicit TenantId match targets the one
        // tenant the originating request actually belonged to.
        List<WebhookSubscription> subscriptions = await db.WebhookSubscriptions.IgnoreQueryFilters()
            .Where(s => s.TenantId == message.TenantId && s.IsEnabled && (s.EventType == message.EventType || s.EventType == "*"))
            .ToListAsync(ct);

        foreach (WebhookSubscription subscription in subscriptions)
        {
            await DeliverOneAsync(db, subscription, message, ct);
        }
    }

    private async Task DeliverOneAsync(PeopleHubDbContext db, WebhookSubscription subscription, WebhookEventMessage message, CancellationToken ct)
    {
        bool success = false;
        int? statusCode = null;
        string? error = null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, subscription.Url)
            {
                Content = new StringContent(message.PayloadJson, Encoding.UTF8, "application/json"),
            };
            request.Headers.Add(EventHeader, message.EventType);
            request.Headers.Add(SignatureHeader, ComputeSignature(subscription.Secret, message.PayloadJson));

            HttpClient client = _httpClientFactory.CreateClient(WebhooksModule.HttpClientName);
            using HttpResponseMessage response = await client.SendAsync(request, ct);
            statusCode = (int)response.StatusCode;
            success = response.IsSuccessStatusCode;
            if (!success)
            {
                error = $"Non-success status code {statusCode}.";
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            error = ex.Message;
        }

        db.WebhookDeliveryLogs.Add(new WebhookDeliveryLog
        {
            TenantId = subscription.TenantId,
            SubscriptionId = subscription.Id,
            EventType = message.EventType,
            Success = success,
            StatusCode = statusCode,
            Error = error,
            AttemptedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(ct);

        if (!success)
        {
            _logger.LogWarning("Webhook delivery to {Url} for event '{EventType}' failed: {Error}", subscription.Url, message.EventType, error);
        }
    }

    private static string ComputeSignature(string secret, string payload) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
}
