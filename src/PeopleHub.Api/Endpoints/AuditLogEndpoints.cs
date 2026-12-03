using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Services;
using static PeopleHub.Api.Endpoints.EndpointSupport;

namespace PeopleHub.Api.Endpoints;

public sealed record AuditLogResponse(
    Guid Id, Guid? ActorId, string EntityName, string EntityId, string Action, string? OldValues, string? NewValues,
    DateTimeOffset CreatedAt);

public static class AuditLogEndpoints
{
    public static IEndpointRouteBuilder MapAuditLogEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/audit-logs", async (
                string? entityName, string? entityId, Guid? actorId, string? action,
                DateTimeOffset? from, DateTimeOffset? to, int? page, int? pageSize,
                PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                if (from is not null && to is not null && to < from)
                {
                    throw new PeopleHubDomainException("Query parameter 'to' cannot be before 'from'.");
                }

                IQueryable<AuditLog> query = db.AuditLogs.AsNoTracking();
                if (!string.IsNullOrWhiteSpace(entityName)) query = query.Where(l => l.EntityName == entityName);
                if (!string.IsNullOrWhiteSpace(entityId)) query = query.Where(l => l.EntityId == entityId);
                if (actorId is Guid actor) query = query.Where(l => l.ActorId == actor);
                if (!string.IsNullOrWhiteSpace(action)) query = query.Where(l => l.Action == action);
                if (from is DateTimeOffset fromTime) query = query.Where(l => l.CreatedAt >= fromTime);
                if (to is DateTimeOffset toTime) query = query.Where(l => l.CreatedAt <= toTime);
                IQueryable<AuditLog> ordered = query.OrderByDescending(l => l.CreatedAt).ThenBy(l => l.Id);

                return TypedResults.Ok(await ToPagedAsync(ordered, paging,
                    l => new AuditLogResponse(l.Id, l.ActorId, l.EntityName, l.EntityId, l.Action, l.OldValues, l.NewValues, l.CreatedAt), ct));
            })
            .WithTags("Audit")
            .WithSummary("List audit log entries, newest first; filter by entityName, entityId, actorId, action and a from/to time range (paged)")
            .Produces<PagedResponse<AuditLogResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PermissionCatalog.AuditView);

        return routes;
    }
}
