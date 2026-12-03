using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Notifications;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

/// <summary>Resolves who is calling: the employee_id claim, or the X-Actor-Employee-Id header when auth is disabled.</summary>
internal static class ModuleCallerContext
{
    public const string ActorHeader = "X-Actor-Employee-Id";

    public static Guid GetActorId(HttpContext http)
    {
        string? claim = http.User.FindFirstValue("employee_id");
        if (Guid.TryParse(claim, out Guid fromClaim))
        {
            return fromClaim;
        }
        if (http.RequestServices.GetService<AuthOptions>() is { Enabled: false }
            && Guid.TryParse(http.Request.Headers[ActorHeader].ToString(), out Guid fromHeader))
        {
            return fromHeader;
        }
        throw new UnauthorizedAccessException("The caller is not linked to an employee (missing employee_id claim).");
    }

    /// <summary>The If-Match header (quotes stripped), or null when the caller did not send one.</summary>
    public static string? GetIfMatch(HttpContext http)
    {
        string value = http.Request.Headers.IfMatch.ToString().Trim().Trim('"');
        return value.Length == 0 ? null : value;
    }

    public static bool IsHrOrAdmin(HttpContext http) =>
        http.User.IsInRole(PeopleHubRoles.Admin) || http.User.IsInRole(PeopleHubRoles.HR);

    public static bool IsManagerOrAbove(HttpContext http) =>
        IsHrOrAdmin(http) || http.User.IsInRole(PeopleHubRoles.Manager);

    public static PagedResponse<T> ToResponse<T>(PagedResult<T> result) =>
        new(result.Items, result.TotalCount, result.Page, result.PageSize);
}

public sealed record NotificationCreateRequest(
    [property: Required] Guid RecipientId,
    [property: Required, MaxLength(100)] string Type,
    [property: Required, MaxLength(250)] string Title,
    [property: MaxLength(2000)] string? Message);

public sealed record NotificationPreferenceRequest(
    [property: Required, MaxLength(100)] string Type,
    bool InAppEnabled,
    bool EmailEnabled,
    bool PushEnabled);

public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/notifications").WithTags("Notifications");

        group.MapGet("/", async (bool? unreadOnly, int? page, int? pageSize, HttpContext http, INotificationService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                Guid actor = ModuleCallerContext.GetActorId(http);
                var result = await service.ListAsync(actor, unreadOnly ?? false, paging.Page, paging.PageSize, ct);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(result));
            })
            .WithSummary("List the caller's notifications, newest first (paged, optional unreadOnly)")
            .Produces<PagedResponse<NotificationDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/unread-count", async (HttpContext http, INotificationService service, CancellationToken ct) =>
            {
                int count = await service.GetUnreadCountAsync(ModuleCallerContext.GetActorId(http), ct);
                return TypedResults.Ok(new { unread = count });
            })
            .WithSummary("Number of unread notifications of the caller")
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/{id:guid}/read", async (Guid id, HttpContext http, INotificationService service, CancellationToken ct) =>
                TypedResults.Ok(await service.MarkReadAsync(ModuleCallerContext.GetActorId(http), id, ct)))
            .WithSummary("Mark one of the caller's notifications as read (idempotent)")
            .Produces<NotificationDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/read-all", async (HttpContext http, INotificationService service, CancellationToken ct) =>
            {
                int changed = await service.MarkAllReadAsync(ModuleCallerContext.GetActorId(http), ct);
                return TypedResults.Ok(new { marked = changed });
            })
            .WithSummary("Mark all of the caller's notifications as read")
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/", async (NotificationCreateRequest request, INotificationService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                NotificationDto created = await service.CreateAsync(
                    new NotificationRequest(request.RecipientId, request.Type, request.Title, request.Message), ct);
                return TypedResults.Created($"/api/notifications/{created.Id}", created);
            })
            .WithSummary("Create an in-app notification for an employee (HR/Admin)")
            .Produces<NotificationDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.NotificationsManage);

        group.MapGet("/preferences", async (HttpContext http, INotificationPreferenceService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ModuleCallerContext.GetActorId(http), ct)))
            .WithSummary("The caller's notification preferences per type (\"*\" is the default; none stored means in-app only)")
            .Produces<IReadOnlyList<NotificationPreferenceDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/preferences", async (NotificationPreferenceRequest request, HttpContext http, INotificationPreferenceService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.UpsertAsync(ModuleCallerContext.GetActorId(http),
                    new NotificationPreferenceDto(request.Type, request.InAppEnabled, request.EmailEnabled, request.PushEnabled), ct));
            })
            .WithSummary("Set the caller's delivery channels for a notification type or type prefix such as \"expense.\"")
            .Produces<NotificationPreferenceDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        routes.MapGet("/api/employees/{employeeId:guid}/notification-preferences", async (Guid employeeId, INotificationPreferenceService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(employeeId, ct)))
            .WithTags("Notifications")
            .WithSummary("Notification preferences of an employee (HR/Admin)")
            .Produces<IReadOnlyList<NotificationPreferenceDto>>()
            .RequireAuthorization(PermissionCatalog.NotificationsManage);

        routes.MapPut("/api/employees/{employeeId:guid}/notification-preferences", async (
                Guid employeeId, NotificationPreferenceRequest request, INotificationPreferenceService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.UpsertAsync(employeeId,
                    new NotificationPreferenceDto(request.Type, request.InAppEnabled, request.EmailEnabled, request.PushEnabled), ct));
            })
            .WithTags("Notifications")
            .WithSummary("Set an employee's notification preference for a type (HR/Admin)")
            .Produces<NotificationPreferenceDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.NotificationsManage);

        return routes;
    }
}
