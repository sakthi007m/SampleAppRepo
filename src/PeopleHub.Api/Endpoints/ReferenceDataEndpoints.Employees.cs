using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Offboarding;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;
using static PeopleHub.Api.Endpoints.EndpointSupport;

namespace PeopleHub.Api.Endpoints;

public static partial class ReferenceDataEndpoints
{
    private static EmployeeResponse ToResponse(Employee e) =>
        new(e.Id, e.Code, e.FirstName, e.LastName, e.Email, e.HireDate, e.Status, e.DepartmentId, e.DesignationId,
            e.ManagerId, e.Phone, e.DateOfBirth, e.TerminationDate);

    /// <summary>Single-employee response for a tracked entity: sets the ETag header and echoes it as Version.</summary>
    private static EmployeeResponse ToDetail(HttpContext http, PeopleHubDbContext db, Employee e)
    {
        var entry = db.Entry(e);
        SetETag(http, entry);
        return ToResponse(e) with { Version = FormatETag(entry.GetVersionToken()).Trim('"') };
    }

    private static async Task<Employee> LoadEmployeeAsync(PeopleHubDbContext db, Guid id, CancellationToken ct) =>
        await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), id);

    private static async Task ValidateEmployeeReferencesAsync(
        PeopleHubDbContext db, Guid? selfId, Guid departmentId, Guid designationId, Guid? managerId, CancellationToken ct)
    {
        await RequireExistsAsync(db.Departments, departmentId, nameof(Department), ct);
        await RequireExistsAsync(db.Designations, designationId, nameof(Designation), ct);
        if (managerId is Guid manager)
        {
            if (manager == selfId)
            {
                throw new PeopleHubDomainException("An employee cannot be their own manager.");
            }
            await RequireExistsAsync(db.Employees, manager, nameof(Employee), ct);
        }
    }

    private static void MapEmployees(RouteGroupBuilder group)
    {
        group.MapPost("/", async (CreateEmployeeRequest request, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                await ValidateEmployeeReferencesAsync(db, null, request.DepartmentId, request.DesignationId, request.ManagerId, ct);

                var employee = new Employee
                {
                    Code = request.Code.Trim(),
                    FirstName = request.FirstName.Trim(),
                    LastName = request.LastName.Trim(),
                    Email = request.Email.Trim(),
                    Phone = request.Phone,
                    HireDate = request.HireDate,
                    DepartmentId = request.DepartmentId,
                    DesignationId = request.DesignationId,
                    ManagerId = request.ManagerId,
                    Status = EmployeeStatus.Active,
                };
                db.Employees.Add(employee);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/employees/{employee.Id}", ToDetail(http, db, employee));
            })
            .WithSummary("Create an Active employee (code and email must be unique)")
            .Produces<EmployeeResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.EmployeesWrite);

        group.MapGet("/", async (
                string? search, Guid? departmentId, EmployeeStatus? status, Guid? managerId, int? page, int? pageSize,
                PeopleHubDbContext db, CancellationToken ct) =>
            {
                IQueryable<Employee> query = db.Employees.AsNoTracking();
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string term = search.Trim().ToLower();
                    query = query.Where(e =>
                        e.Code.ToLower().Contains(term) || e.FirstName.ToLower().Contains(term) ||
                        e.LastName.ToLower().Contains(term) || e.Email.ToLower().Contains(term));
                }
                if (departmentId is Guid department) query = query.Where(e => e.DepartmentId == department);
                if (status is EmployeeStatus employeeStatus) query = query.Where(e => e.Status == employeeStatus);
                if (managerId is Guid manager) query = query.Where(e => e.ManagerId == manager);
                IQueryable<Employee> ordered = query.OrderBy(e => e.Code);

                if (page is null)
                {
                    return Results.Ok((await ordered.Take(200).ToListAsync(ct)).Select(ToResponse).ToList());
                }
                return Results.Ok(await ToPagedAsync(ordered, PageRequest.From(page, pageSize), ToResponse, ct));
            })
            .WithSummary("List employees; filter by search (code/name/email), departmentId, status, managerId. Plain array (first 200) unless 'page' is supplied")
            .Produces<List<EmployeeResponse>>()
            .Produces<PagedResponse<EmployeeResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Employee employee = await LoadEmployeeAsync(db, id, ct);
                return TypedResults.Ok(ToDetail(http, db, employee));
            })
            .WithSummary("Get an employee by id; the ETag header carries the version for If-Match")
            .Produces<EmployeeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/{id:guid}", async (Guid id, UpdateEmployeeRequest request, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                Employee employee = await LoadEmployeeAsync(db, id, ct);
                IResult? precondition = CheckIfMatch(http, db.Entry(employee), required: true);
                if (precondition is not null)
                {
                    return precondition;
                }
                await ValidateEmployeeReferencesAsync(db, id, request.DepartmentId, request.DesignationId, request.ManagerId, ct);

                employee.FirstName = request.FirstName.Trim();
                employee.LastName = request.LastName.Trim();
                employee.Email = request.Email.Trim();
                employee.Phone = request.Phone;
                employee.DateOfBirth = request.DateOfBirth;
                employee.HireDate = request.HireDate;
                employee.DepartmentId = request.DepartmentId;
                employee.DesignationId = request.DesignationId;
                employee.ManagerId = request.ManagerId;
                return await SaveEmployeeAsync(http, db, employee, ct);
            })
            .WithSummary("Update an employee. Requires If-Match with the ETag from a previous read (428 if missing, 412 if stale)")
            .Produces<EmployeeResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired)
            .RequireAuthorization(PermissionCatalog.EmployeesWrite);

        group.MapPost("/{id:guid}/terminate", async (Guid id, TerminateEmployeeRequest? request, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Employee employee = await LoadEmployeeAsync(db, id, ct);
                IResult? precondition = CheckIfMatch(http, db.Entry(employee), required: false);
                if (precondition is not null)
                {
                    return precondition;
                }
                if (employee.Status == EmployeeStatus.Terminated)
                {
                    throw new InvalidStateTransitionException($"Employee '{employee.Code}' is already Terminated.");
                }
                DateOnly date = request?.TerminationDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
                if (date < employee.HireDate)
                {
                    throw new PeopleHubDomainException("Termination date cannot be before the hire date.");
                }
                employee.Status = EmployeeStatus.Terminated;
                employee.TerminationDate = date;
                // Auto-create the offboarding checklist in the same unit of work as the termination,
                // mirroring how accepting an Offer auto-creates an onboarding checklist.
                (OffboardingChecklist checklist, List<OffboardingTask> tasks) =
                    OffboardingService.BuildDefaultChecklist(employee.Id, date, employee.ManagerId);
                db.OffboardingChecklists.Add(checklist);
                db.OffboardingTasks.AddRange(tasks);
                return await SaveEmployeeAsync(http, db, employee, ct);
            })
            .WithSummary("Terminate an employee (sets status Terminated and the termination date; If-Match optional)")
            .Produces<EmployeeResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .RequireAuthorization(PermissionCatalog.EmployeesWrite);

        group.MapPost("/{id:guid}/deactivate", (Guid id, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
                ChangeStatusAsync(id, EmployeeStatus.Active, EmployeeStatus.OnLeave, http, db, ct))
            .WithSummary("Deactivate an Active employee (status becomes OnLeave; If-Match optional)")
            .Produces<EmployeeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .RequireAuthorization(PermissionCatalog.EmployeesWrite);

        group.MapPost("/{id:guid}/activate", (Guid id, HttpContext http, PeopleHubDbContext db, CancellationToken ct) =>
                ChangeStatusAsync(id, EmployeeStatus.OnLeave, EmployeeStatus.Active, http, db, ct))
            .WithSummary("Re-activate an OnLeave employee (If-Match optional)")
            .Produces<EmployeeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .RequireAuthorization(PermissionCatalog.EmployeesWrite);
    }

    private static void MapOrgChart(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/org-chart", async (PeopleHubDbContext db, CancellationToken ct) =>
            {
                var rows = await db.Employees.AsNoTracking()
                    .Select(e => new { e.Id, e.Code, e.FirstName, e.LastName, e.ManagerId })
                    .ToListAsync(ct);
                var byManager = rows.ToLookup(r => r.ManagerId);

                // visited guards against a manager cycle (not itself validated elsewhere - see
                // docs/roadmap-and-risks.md "Org hierarchy rules") so bad data stops recursing
                // instead of looping forever.
                List<OrgChartNode> BuildChildren(Guid? managerId, HashSet<Guid> visited) =>
                    byManager[managerId]
                        .Where(r => visited.Add(r.Id))
                        .Select(r => new OrgChartNode(r.Id, r.Code, $"{r.FirstName} {r.LastName}", BuildChildren(r.Id, visited)))
                        .ToList();

                List<OrgChartNode> roots = BuildChildren(null, new HashSet<Guid>());
                return TypedResults.Ok(roots);
            })
            .WithTags("Employees")
            .WithSummary("The employee hierarchy as a tree, rooted at employees with no manager")
            .Produces<IReadOnlyList<OrgChartNode>>()
            .RequireAuthorization(PermissionCatalog.EmployeesRead);
    }

    private static async Task<IResult> ChangeStatusAsync(
        Guid id, EmployeeStatus from, EmployeeStatus to, HttpContext http, PeopleHubDbContext db, CancellationToken ct)
    {
        Employee employee = await LoadEmployeeAsync(db, id, ct);
        IResult? precondition = CheckIfMatch(http, db.Entry(employee), required: false);
        if (precondition is not null)
        {
            return precondition;
        }
        if (employee.Status != from)
        {
            throw new InvalidStateTransitionException($"Employee '{employee.Code}' is {employee.Status}; expected {from}.");
        }
        employee.Status = to;
        return await SaveEmployeeAsync(http, db, employee, ct);
    }

    private static async Task<IResult> SaveEmployeeAsync(HttpContext http, PeopleHubDbContext db, Employee employee, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ConcurrencyConflict();
        }
        return Results.Ok(ToDetail(http, db, employee));
    }
}
