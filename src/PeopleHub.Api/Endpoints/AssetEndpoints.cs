using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;
using static PeopleHub.Api.Endpoints.EndpointSupport;

namespace PeopleHub.Api.Endpoints;

public sealed record CreateAssetRequest(
    [property: Required, MaxLength(50)] string Tag,
    [property: Required, MaxLength(200)] string Name,
    [property: MaxLength(100)] string? Category,
    [property: MaxLength(100)] string? SerialNumber,
    DateOnly? PurchaseDate,
    [property: Range(0, 1_000_000_000)] decimal PurchaseCost);

public sealed record UpdateAssetRequest(
    [property: Required, MaxLength(200)] string Name,
    [property: MaxLength(100)] string? Category,
    [property: MaxLength(100)] string? SerialNumber,
    DateOnly? PurchaseDate,
    [property: Range(0, 1_000_000_000)] decimal PurchaseCost,
    AssetStatus Status);

public sealed record AssignAssetRequest([property: Required] Guid EmployeeId, [property: MaxLength(1000)] string? Notes);

public sealed record AssetResponse(
    Guid Id, string Tag, string Name, string? Category, string? SerialNumber, DateOnly? PurchaseDate,
    decimal PurchaseCost, AssetStatus Status, string? Version = null);

public sealed record AssetAssignmentResponse(
    Guid Id, Guid AssetId, Guid EmployeeId, DateTimeOffset AssignedAt, DateTimeOffset? ReturnedAt, string? Notes);

public static class AssetEndpoints
{
    public static IEndpointRouteBuilder MapAssetEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/assets").WithTags("Assets");

        group.MapPost("/", async (CreateAssetRequest request, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                var asset = new Asset
                {
                    Tag = request.Tag.Trim(),
                    Name = request.Name.Trim(),
                    Category = request.Category,
                    SerialNumber = request.SerialNumber,
                    PurchaseDate = request.PurchaseDate,
                    PurchaseCost = request.PurchaseCost,
                    Status = AssetStatus.Available,
                };
                db.Assets.Add(asset);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/assets/{asset.Id}", ToDetail(http, db, asset));
            })
            .WithSummary("Create an Available asset (tag must be unique)")
            .Produces<AssetResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.AssetsManage);

        group.MapGet("/", async (
                string? search, AssetStatus? status, string? category, int? page, int? pageSize,
                PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                IQueryable<Asset> query = db.Assets.AsNoTracking();
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string term = search.Trim().ToLower();
                    query = query.Where(a => a.Tag.ToLower().Contains(term) || a.Name.ToLower().Contains(term));
                }
                if (status is AssetStatus assetStatus) query = query.Where(a => a.Status == assetStatus);
                if (!string.IsNullOrWhiteSpace(category)) query = query.Where(a => a.Category == category);
                IQueryable<Asset> ordered = query.OrderBy(a => a.Tag);
                return TypedResults.Ok(await ToPagedAsync(ordered, paging, a => ToResponse(a), ct));
            })
            .WithSummary("List assets; filter by search (tag/name), status, category (paged)")
            .Produces<PagedResponse<AssetResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Asset asset = await LoadAsync(db, id, ct);
                return TypedResults.Ok(ToDetail(http, db, asset));
            })
            .WithSummary("Get an asset; the ETag header carries its version")
            .Produces<AssetResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/{id:guid}", async (Guid id, UpdateAssetRequest request, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                Asset asset = await LoadAsync(db, id, ct);
                IResult? precondition = CheckIfMatch(http, db.Entry(asset), required: false);
                if (precondition is not null)
                {
                    return precondition;
                }
                if (request.Status != asset.Status
                    && (asset.Status == AssetStatus.Assigned || request.Status == AssetStatus.Assigned))
                {
                    throw new InvalidStateTransitionException(
                        "Assigned status is managed by the assign and return operations and cannot be set or cleared here.");
                }

                asset.Name = request.Name.Trim();
                asset.Category = request.Category;
                asset.SerialNumber = request.SerialNumber;
                asset.PurchaseDate = request.PurchaseDate;
                asset.PurchaseCost = request.PurchaseCost;
                asset.Status = request.Status;
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return ConcurrencyConflict();
                }
                return Results.Ok(ToDetail(http, db, asset));
            })
            .WithSummary("Update an asset (tag is immutable). If-Match optional; 412 when stale")
            .Produces<AssetResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .RequireAuthorization(PermissionCatalog.AssetsManage);

        group.MapPost("/{id:guid}/assign", async (Guid id, AssignAssetRequest request, IAssetService service, CancellationToken ct) =>
            {
                Validate(request);
                AssetAssignment assignment = await service.AssignAsync(id, request.EmployeeId, request.Notes, ct);
                return TypedResults.Ok(ToResponse(assignment));
            })
            .WithSummary("Assign an Available asset to an active employee")
            .Produces<AssetAssignmentResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.AssetsManage);

        group.MapPost("/{id:guid}/return", async (Guid id, IAssetService service, CancellationToken ct) =>
            TypedResults.Ok(ToResponse(await service.ReturnAsync(id, ct))))
            .WithSummary("Return an assigned asset (closes the active assignment, asset becomes Available)")
            .Produces<AssetAssignmentResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.AssetsManage);

        group.MapGet("/{id:guid}/assignments", async (Guid id, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                await RequireExistsAsync(db.Assets, id, nameof(Asset), ct);
                IQueryable<AssetAssignment> query = db.AssetAssignments.AsNoTracking()
                    .Where(a => a.AssetId == id).OrderByDescending(a => a.AssignedAt).ThenBy(a => a.Id);
                return TypedResults.Ok(await ToPagedAsync(query, paging, ToResponse, ct));
            })
            .WithSummary("Assignment history of an asset, newest first (paged)")
            .Produces<PagedResponse<AssetAssignmentResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        return routes;
    }

    private static async Task<Asset> LoadAsync(PeopleHubDbContext db, Guid id, CancellationToken ct) =>
        await db.Assets.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Asset), id);

    private static AssetResponse ToResponse(Asset a) =>
        new(a.Id, a.Tag, a.Name, a.Category, a.SerialNumber, a.PurchaseDate, a.PurchaseCost, a.Status);

    private static AssetResponse ToDetail(HttpContext http, PeopleHubDbContext db, Asset a)
    {
        var entry = db.Entry(a);
        SetETag(http, entry);
        return ToResponse(a) with { Version = FormatETag(entry.GetVersionToken()).Trim('"') };
    }

    private static AssetAssignmentResponse ToResponse(AssetAssignment a) =>
        new(a.Id, a.AssetId, a.EmployeeId, a.AssignedAt, a.ReturnedAt, a.Notes);
}
