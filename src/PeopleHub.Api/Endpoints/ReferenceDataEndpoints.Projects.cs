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
    private static void MapProjects(RouteGroupBuilder group)
    {
        group.MapPost("/", async (CreateProjectRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                await RequireExistsAsync(db.Employees, request.ManagerId, nameof(Employee), ct);
                var project = new Project
                {
                    Code = request.Code.Trim(),
                    Name = request.Name.Trim(),
                    Description = request.Description,
                    StartDate = request.StartDate,
                    Budget = request.Budget,
                    ManagerId = request.ManagerId,
                    Status = ProjectStatus.Active,
                };
                db.Projects.Add(project);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/projects/{project.Id}", ToResponse(project));
            })
            .WithSummary("Create an Active project managed by an existing employee")
            .Produces<ProjectResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.ProjectsManage);

        group.MapGet("/", async (ProjectStatus? status, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                IQueryable<Project> query = db.Projects.AsNoTracking();
                if (status is ProjectStatus projectStatus) query = query.Where(p => p.Status == projectStatus);
                IQueryable<Project> ordered = query.OrderBy(p => p.Code);
                if (page is null)
                {
                    return Results.Ok((await ordered.Take(200).ToListAsync(ct)).Select(ToResponse).ToList());
                }
                return Results.Ok(await ToPagedAsync(ordered, PageRequest.From(page, pageSize), ToResponse, ct));
            })
            .WithSummary("List projects, optionally by status. Plain array (first 200) unless 'page' is supplied")
            .Produces<List<ProjectResponse>>()
            .Produces<PagedResponse<ProjectResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Project project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Project), id);
                return TypedResults.Ok(ToResponse(project));
            })
            .WithSummary("Get a project by id")
            .Produces<ProjectResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/{id:guid}", async (Guid id, UpdateProjectRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                if (request.EndDate is DateOnly end && end < request.StartDate)
                {
                    throw new PeopleHubDomainException("Project end date cannot be before its start date.");
                }
                if (request.Budget < 0)
                {
                    throw new PeopleHubDomainException("Project budget cannot be negative.");
                }
                Project project = await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Project), id);
                await RequireExistsAsync(db.Employees, request.ManagerId, nameof(Employee), ct);
                project.Name = request.Name.Trim();
                project.Description = request.Description;
                project.StartDate = request.StartDate;
                project.EndDate = request.EndDate;
                project.Budget = request.Budget;
                project.Status = request.Status;
                project.ManagerId = request.ManagerId;
                await db.SaveChangesAsync(ct);
                return TypedResults.Ok(ToResponse(project));
            })
            .WithSummary("Update a project (the code is immutable)")
            .Produces<ProjectResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.ProjectsManage);

        group.MapPost("/{id:guid}/assignments", async (Guid id, CreateProjectAssignmentRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                await RequireExistsAsync(db.Projects, id, nameof(Project), ct);
                await RequireExistsAsync(db.Employees, request.EmployeeId, nameof(Employee), ct);
                if (request.EndDate is DateOnly end && end < request.StartDate)
                {
                    throw new PeopleHubDomainException("Assignment end date cannot be before its start date.");
                }
                var assignment = new ProjectAssignment
                {
                    ProjectId = id,
                    EmployeeId = request.EmployeeId,
                    Role = request.Role,
                    AllocationPercent = request.AllocationPercent,
                    StartDate = request.StartDate,
                    EndDate = request.EndDate,
                };
                db.ProjectAssignments.Add(assignment);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/projects/{id}/assignments/{assignment.Id}", ToResponse(assignment));
            })
            .WithSummary("Assign an employee to a project (required before logging timesheet hours)")
            .Produces<ProjectAssignmentResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.ProjectsManage);

        group.MapGet("/{id:guid}/assignments", async (Guid id, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                await RequireExistsAsync(db.Projects, id, nameof(Project), ct);
                IQueryable<ProjectAssignment> query = db.ProjectAssignments.AsNoTracking()
                    .Where(a => a.ProjectId == id)
                    .OrderBy(a => a.StartDate).ThenBy(a => a.Id);
                return TypedResults.Ok(await ToPagedAsync(query, paging, ToResponse, ct));
            })
            .WithSummary("List a project's assignments (paged)")
            .Produces<PagedResponse<ProjectAssignmentResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapDelete("/{id:guid}/assignments/{assignmentId:guid}", async (Guid id, Guid assignmentId, PeopleHubDbContext db, CancellationToken ct) =>
            {
                ProjectAssignment assignment = await db.ProjectAssignments
                    .FirstOrDefaultAsync(a => a.Id == assignmentId && a.ProjectId == id, ct)
                    ?? throw new EntityNotFoundException(nameof(ProjectAssignment), assignmentId);
                db.ProjectAssignments.Remove(assignment);
                await db.SaveChangesAsync(ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Remove an employee's assignment from a project")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.ProjectsManage);
    }
}
