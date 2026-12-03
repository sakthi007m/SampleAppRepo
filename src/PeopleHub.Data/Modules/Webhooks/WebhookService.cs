using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Webhooks;

public interface IWebhookService
{
    Task<IReadOnlyList<WebhookSubscriptionDto>> ListSubscriptionsAsync(CancellationToken ct = default);
    Task<WebhookSubscriptionCreated> CreateSubscriptionAsync(WebhookSubscriptionInput input, CancellationToken ct = default);
    Task<WebhookSubscriptionDto> UpdateSubscriptionAsync(Guid id, WebhookSubscriptionInput input, CancellationToken ct = default);
    Task DeleteSubscriptionAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<WebhookDeliveryLogDto>> ListDeliveryLogsAsync(Guid subscriptionId, CancellationToken ct = default);
}

public sealed class WebhookService : IWebhookService
{
    private readonly PeopleHubDbContext _db;

    public WebhookService(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<WebhookSubscriptionDto>> ListSubscriptionsAsync(CancellationToken ct = default)
    {
        List<WebhookSubscription> rows = await _db.WebhookSubscriptions.AsNoTracking().OrderBy(s => s.EventType).ToListAsync(ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<WebhookSubscriptionCreated> CreateSubscriptionAsync(WebhookSubscriptionInput input, CancellationToken ct = default)
    {
        Validate(input);
        var subscription = new WebhookSubscription
        {
            EventType = input.EventType.Trim(), Url = input.Url.Trim(), Secret = GenerateSecret(), IsEnabled = input.IsEnabled,
        };
        _db.WebhookSubscriptions.Add(subscription);
        await _db.SaveChangesAsync(ct);
        return new WebhookSubscriptionCreated(subscription.Id, subscription.EventType, subscription.Url, subscription.Secret, subscription.IsEnabled);
    }

    public async Task<WebhookSubscriptionDto> UpdateSubscriptionAsync(Guid id, WebhookSubscriptionInput input, CancellationToken ct = default)
    {
        Validate(input);
        WebhookSubscription subscription = await _db.WebhookSubscriptions.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(WebhookSubscription), id);
        subscription.EventType = input.EventType.Trim();
        subscription.Url = input.Url.Trim();
        subscription.IsEnabled = input.IsEnabled;
        await _db.SaveChangesAsync(ct);
        return ToDto(subscription);
    }

    public async Task DeleteSubscriptionAsync(Guid id, CancellationToken ct = default)
    {
        WebhookSubscription subscription = await _db.WebhookSubscriptions.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(WebhookSubscription), id);
        _db.WebhookSubscriptions.Remove(subscription);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<WebhookDeliveryLogDto>> ListDeliveryLogsAsync(Guid subscriptionId, CancellationToken ct = default)
    {
        List<WebhookDeliveryLog> rows = await _db.WebhookDeliveryLogs.AsNoTracking()
            .Where(l => l.SubscriptionId == subscriptionId)
            .OrderByDescending(l => l.AttemptedAt)
            .Take(100)
            .ToListAsync(ct);
        return rows.Select(l => new WebhookDeliveryLogDto(l.Id, l.EventType, l.Success, l.StatusCode, l.Error, l.AttemptedAt)).ToList();
    }

    private static void Validate(WebhookSubscriptionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.EventType) || input.EventType.Trim().Length > 100)
        {
            throw new PeopleHubDomainException("eventType is required and may be at most 100 characters. Use '*' to receive every event.");
        }
        if (!Uri.TryCreate(input.Url, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https"))
        {
            throw new InvalidWebhookUrlException(input.Url ?? string.Empty);
        }
    }

    private static string GenerateSecret() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private static WebhookSubscriptionDto ToDto(WebhookSubscription s) =>
        new(s.Id, s.EventType, s.Url, Mask(s.Secret), s.IsEnabled);

    private static string Mask(string secret) => secret.Length <= 4 ? "****" : "****" + secret[^4..];
}
