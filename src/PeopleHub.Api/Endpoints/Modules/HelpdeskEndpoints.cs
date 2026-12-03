using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Helpdesk;
using PeopleHub.Data.Modules.Identity;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record CreateHelpdeskCaseBody(
    [property: Required] Guid RequesterId,
    [property: Required, MaxLength(250)] string Subject,
    [property: MaxLength(4000)] string? Description,
    [property: Required, MaxLength(100)] string Category,
    HelpdeskCasePriority Priority = HelpdeskCasePriority.Medium);

public sealed record AssignHelpdeskCaseBody([property: Required] Guid AssigneeId);

public sealed record UpdateHelpdeskCaseStatusBody([property: Required] HelpdeskCaseStatus Status);

public sealed record AddHelpdeskCommentBody([property: Required] Guid AuthorId, [property: Required, MaxLength(4000)] string Body);

public static class HelpdeskEndpoints
{
    public static WebApplication MapHelpdeskEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/helpdesk-cases").WithTags("Helpdesk");

        group.MapGet("/", async (
                HelpdeskCaseStatus? status, Guid? requesterId, int? page, int? pageSize,
                IHelpdeskService service, CancellationToken ct) =>
            {
                PageRequest p = PageRequest.From(page, pageSize);
                var result = await service.ListAsync(status, requesterId, p.Page, p.PageSize, ct);
                return TypedResults.Ok(new PagedResponse<HelpdeskCaseDto>(result.Items, result.TotalCount, result.Page, result.PageSize));
            })
            .WithSummary("List helpdesk cases (filter: status, requesterId; paged)")
            .Produces<PagedResponse<HelpdeskCaseDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, IHelpdeskService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .Produces<HelpdeskCaseDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/", async (CreateHelpdeskCaseBody body, IHelpdeskService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var created = await service.CreateAsync(
                    new CreateHelpdeskCaseInput(body.RequesterId, body.Subject, body.Description, body.Category, body.Priority), ct);
                return Results.Created($"/api/helpdesk-cases/{created.Id}", created);
            })
            .Produces<HelpdeskCaseDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/{id:guid}/assign", async (Guid id, AssignHelpdeskCaseBody body, IHelpdeskService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AssignAsync(id, body.AssigneeId, ct)))
            .Produces<HelpdeskCaseDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.HelpdeskManage);

        group.MapPost("/{id:guid}/status", async (Guid id, UpdateHelpdeskCaseStatusBody body, IHelpdeskService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateStatusAsync(id, body.Status, ct)))
            .Produces<HelpdeskCaseDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.HelpdeskManage);

        group.MapGet("/{id:guid}/comments", async (Guid id, IHelpdeskService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListCommentsAsync(id, ct)))
            .Produces<IReadOnlyList<HelpdeskCaseCommentDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/{id:guid}/comments", async (Guid id, AddHelpdeskCommentBody body, IHelpdeskService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var created = await service.AddCommentAsync(id, body.AuthorId, body.Body, ct);
                return Results.Created($"/api/helpdesk-cases/{id}/comments/{created.Id}", created);
            })
            .Produces<HelpdeskCaseCommentDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        return app;
    }
}
