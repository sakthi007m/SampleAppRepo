using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Webhooks;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record WebhookSubscriptionBody(
    [property: Required, MaxLength(100)] string EventType,
    [property: Required, MaxLength(2000)] string Url,
    bool IsEnabled = true);

public static class WebhookEndpoints
{
    public static WebApplication MapWebhookEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/webhooks").WithTags("Webhooks");

        group.MapGet("/", async (IWebhookService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListSubscriptionsAsync(ct)))
            .WithSummary("List webhook subscriptions (secrets are masked)")
            .Produces<IReadOnlyList<WebhookSubscriptionDto>>()
            .RequireAuthorization(PermissionCatalog.WebhooksManage);

        group.MapPost("/", async (WebhookSubscriptionBody body, IWebhookService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var created = await service.CreateSubscriptionAsync(new WebhookSubscriptionInput(body.EventType, body.Url, body.IsEnabled), ct);
                return Results.Created($"/api/webhooks/{created.Id}", created);
            })
            .WithSummary("Subscribe to an event type (or '*' for every event); the full secret is only ever returned here, once")
            .Produces<WebhookSubscriptionCreated>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PermissionCatalog.WebhooksManage);

        group.MapPut("/{id:guid}", async (Guid id, WebhookSubscriptionBody body, IWebhookService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                return TypedResults.Ok(await service.UpdateSubscriptionAsync(id, new WebhookSubscriptionInput(body.EventType, body.Url, body.IsEnabled), ct));
            })
            .Produces<WebhookSubscriptionDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.WebhooksManage);

        group.MapDelete("/{id:guid}", async (Guid id, IWebhookService service, CancellationToken ct) =>
            {
                await service.DeleteSubscriptionAsync(id, ct);
                return Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.WebhooksManage);

        group.MapGet("/{id:guid}/deliveries", async (Guid id, IWebhookService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListDeliveryLogsAsync(id, ct)))
            .WithSummary("Last 100 delivery attempts for a subscription, newest first")
            .Produces<IReadOnlyList<WebhookDeliveryLogDto>>()
            .RequireAuthorization(PermissionCatalog.WebhooksManage);

        return app;
    }
}
