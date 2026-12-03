using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Services;
using static PeopleHub.Api.Endpoints.EndpointSupport;

namespace PeopleHub.Api.Endpoints;

public static partial class ReferenceDataEndpoints
{
    private static void MapDepartments(RouteGroupBuilder group)
    {
        group.MapPost("/", async (CreateDepartmentRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                var department = new Department { Name = request.Name.Trim(), Description = request.Description };
                db.Departments.Add(department);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/departments/{department.Id}", ToResponse(department));
            })
            .WithSummary("Create a department (needed before creating employees)")
            .Produces<DepartmentResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.DepartmentsManage);

        group.MapGet("/", async (int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                IQueryable<Department> query = db.Departments.AsNoTracking().OrderBy(d => d.Name);
                if (page is null)
                {
                    return Results.Ok((await query.Take(200).ToListAsync(ct)).Select(ToResponse).ToList());
                }
                return Results.Ok(await ToPagedAsync(query, PageRequest.From(page, pageSize), ToResponse, ct));
            })
            .WithSummary("List departments (plain array; paged envelope when 'page' is supplied)")
            .Produces<List<DepartmentResponse>>()
            .Produces<PagedResponse<DepartmentResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Department department = await db.Departments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Department), id);
                return TypedResults.Ok(ToResponse(department));
            })
            .WithSummary("Get a department by id")
            .Produces<DepartmentResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/{id:guid}", async (Guid id, UpdateDepartmentRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                Department department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Department), id);
                department.Name = request.Name.Trim();
                department.Description = request.Description;
                await db.SaveChangesAsync(ct);
                return TypedResults.Ok(ToResponse(department));
            })
            .WithSummary("Update a department")
            .Produces<DepartmentResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.DepartmentsManage);

        group.MapDelete("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Department department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Department), id);
                if (await db.Employees.AnyAsync(e => e.DepartmentId == id, ct))
                {
                    throw new InvalidStateTransitionException($"Department '{department.Name}' still has employees and cannot be deleted.");
                }
                db.Departments.Remove(department);
                await db.SaveChangesAsync(ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Delete a department (409 if employees belong to it)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.DepartmentsManage);
    }

    private static void MapDesignations(RouteGroupBuilder group)
    {
        group.MapPost("/", async (CreateDesignationRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                var designation = new Designation { Title = request.Title.Trim(), Level = request.Level };
                db.Designations.Add(designation);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/designations/{designation.Id}", ToResponse(designation));
            })
            .WithSummary("Create a designation (needed before creating employees)")
            .Produces<DesignationResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.DesignationsManage);

        group.MapGet("/", async (int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                IQueryable<Designation> query = db.Designations.AsNoTracking().OrderBy(d => d.Level).ThenBy(d => d.Title);
                if (page is null)
                {
                    return Results.Ok((await query.Take(200).ToListAsync(ct)).Select(ToResponse).ToList());
                }
                return Results.Ok(await ToPagedAsync(query, PageRequest.From(page, pageSize), ToResponse, ct));
            })
            .WithSummary("List designations (plain array; paged envelope when 'page' is supplied)")
            .Produces<List<DesignationResponse>>()
            .Produces<PagedResponse<DesignationResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Designation designation = await db.Designations.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Designation), id);
                return TypedResults.Ok(ToResponse(designation));
            })
            .WithSummary("Get a designation by id")
            .Produces<DesignationResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/{id:guid}", async (Guid id, UpdateDesignationRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                Designation designation = await db.Designations.FirstOrDefaultAsync(d => d.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Designation), id);
                designation.Title = request.Title.Trim();
                designation.Level = request.Level;
                await db.SaveChangesAsync(ct);
                return TypedResults.Ok(ToResponse(designation));
            })
            .WithSummary("Update a designation")
            .Produces<DesignationResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.DesignationsManage);

        group.MapDelete("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Designation designation = await db.Designations.FirstOrDefaultAsync(d => d.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Designation), id);
                if (await db.Employees.AnyAsync(e => e.DesignationId == id, ct))
                {
                    throw new InvalidStateTransitionException($"Designation '{designation.Title}' is assigned to employees and cannot be deleted.");
                }
                db.Designations.Remove(designation);
                await db.SaveChangesAsync(ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Delete a designation (409 if employees hold it)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.DesignationsManage);
    }
}
