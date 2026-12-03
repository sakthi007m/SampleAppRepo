using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Services;
using static PeopleHub.Api.Endpoints.EndpointSupport;

namespace PeopleHub.Api.Endpoints;

public sealed record CreateLeaveTypeRequest(
    [property: Required, MaxLength(100)] string Name,
    [property: Range(0, 366)] decimal DefaultDaysPerYear,
    bool IsPaid = true);

public sealed record LeaveTypeResponse(Guid Id, string Name, decimal DefaultDaysPerYear, bool IsPaid);

public sealed record LeaveBalanceResponse(Guid Id, Guid EmployeeId, Guid LeaveTypeId, int Year, decimal Balance, decimal Used);

public sealed record CreateLeaveRequestRequest(
    [property: Required] Guid EmployeeId,
    [property: Required] Guid LeaveTypeId,
    [property: Required] DateOnly StartDate,
    [property: Required] DateOnly EndDate,
    [property: MaxLength(1000)] string? Reason);

public sealed record ApproveLeaveRequest([property: Required] Guid ApproverId);
public sealed record RejectLeaveRequest([property: Required] Guid ReviewerId);
public sealed record CancelLeaveRequest([property: Required] Guid CancelledById);

public sealed record LeaveRequestResponse(
    Guid Id, Guid EmployeeId, Guid LeaveTypeId, DateOnly StartDate, DateOnly EndDate, decimal Days, string? Reason,
    LeaveRequestStatus Status, Guid? ReviewedById, DateTimeOffset? ReviewedAt, Guid? CancelledById, DateTimeOffset? CancelledAt);

public static class LeaveEndpoints
{
    public static IEndpointRouteBuilder MapLeaveEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder types = routes.MapGroup("/api/leave-types").WithTags("Leave");
        RouteGroupBuilder requests = routes.MapGroup("/api/leave-requests").WithTags("Leave");

        types.MapGet("/", async (int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                IQueryable<LeaveType> query = db.LeaveTypes.AsNoTracking().OrderBy(t => t.Name);
                return TypedResults.Ok(await ToPagedAsync(query, paging, ToResponse, ct));
            })
            .WithSummary("List leave types (paged)")
            .Produces<PagedResponse<LeaveTypeResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        types.MapPost("/", async (CreateLeaveTypeRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                var leaveType = new LeaveType
                {
                    Name = request.Name.Trim(),
                    DefaultDaysPerYear = request.DefaultDaysPerYear,
                    IsPaid = request.IsPaid,
                };
                db.LeaveTypes.Add(leaveType);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/leave-types/{leaveType.Id}", ToResponse(leaveType));
            })
            .WithSummary("Create a leave type")
            .Produces<LeaveTypeResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.LeaveManage);

        routes.MapGet("/api/employees/{employeeId:guid}/leave-balances", async (
                Guid employeeId, int? year, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                await RequireExistsAsync(db.Employees, employeeId, nameof(Employee), ct);
                IQueryable<LeaveBalance> query = db.LeaveBalances.AsNoTracking().Where(b => b.EmployeeId == employeeId);
                if (year is int balanceYear) query = query.Where(b => b.Year == balanceYear);
                IQueryable<LeaveBalance> ordered = query.OrderByDescending(b => b.Year).ThenBy(b => b.LeaveTypeId);
                return TypedResults.Ok(await ToPagedAsync(ordered, paging, ToResponse, ct));
            })
            .WithTags("Leave")
            .WithSummary("Leave balances of an employee, optionally for one year (paged)")
            .Produces<PagedResponse<LeaveBalanceResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        requests.MapPost("/", async (CreateLeaveRequestRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                if (request.EndDate < request.StartDate)
                {
                    throw new PeopleHubDomainException("Leave end date cannot be before its start date.");
                }
                await RequireActiveEmployeeAsync(db, request.EmployeeId, ct);
                await RequireExistsAsync(db.LeaveTypes, request.LeaveTypeId, nameof(LeaveType), ct);

                bool overlaps = await db.LeaveRequests.AnyAsync(r =>
                    r.EmployeeId == request.EmployeeId
                    && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved)
                    && r.StartDate <= request.EndDate && r.EndDate >= request.StartDate, ct);
                if (overlaps)
                {
                    throw new InvalidStateTransitionException("The employee already has a pending or approved leave request overlapping these dates.");
                }

                var leaveRequest = new LeaveRequest
                {
                    EmployeeId = request.EmployeeId,
                    LeaveTypeId = request.LeaveTypeId,
                    StartDate = request.StartDate,
                    EndDate = request.EndDate,
                    Days = request.EndDate.DayNumber - request.StartDate.DayNumber + 1, // inclusive calendar days
                    Reason = request.Reason,
                    Status = LeaveRequestStatus.Pending,
                };
                db.LeaveRequests.Add(leaveRequest);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/leave-requests/{leaveRequest.Id}", ToResponse(leaveRequest));
            })
            .WithSummary("Submit a Pending leave request (days = inclusive calendar days)")
            .Produces<LeaveRequestResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        requests.MapGet("/", async (
                Guid? employeeId, LeaveRequestStatus? status, Guid? leaveTypeId, DateOnly? from, DateOnly? to,
                int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                IQueryable<LeaveRequest> query = db.LeaveRequests.AsNoTracking();
                if (employeeId is Guid employee) query = query.Where(r => r.EmployeeId == employee);
                if (status is LeaveRequestStatus requestStatus) query = query.Where(r => r.Status == requestStatus);
                if (leaveTypeId is Guid leaveType) query = query.Where(r => r.LeaveTypeId == leaveType);
                if (from is DateOnly fromDate) query = query.Where(r => r.EndDate >= fromDate);
                if (to is DateOnly toDate) query = query.Where(r => r.StartDate <= toDate);
                IQueryable<LeaveRequest> ordered = query.OrderByDescending(r => r.StartDate).ThenBy(r => r.Id);
                return TypedResults.Ok(await ToPagedAsync(ordered, paging, ToResponse, ct));
            })
            .WithSummary("List leave requests; filter by employeeId, status, leaveTypeId and an overlapping from/to date range (paged)")
            .Produces<PagedResponse<LeaveRequestResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        requests.MapGet("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                LeaveRequest request = await db.LeaveRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(LeaveRequest), id);
                return TypedResults.Ok(ToResponse(request));
            })
            .WithSummary("Get a leave request")
            .Produces<LeaveRequestResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        requests.MapPost("/{id:guid}/approve", async (Guid id, ApproveLeaveRequest request, ILeaveService service, CancellationToken ct) =>
            {
                Validate(request);
                return TypedResults.Ok(ToResponse(await service.ApproveAsync(id, request.ApproverId, ct)));
            })
            .WithSummary("Approve a Pending request and deduct its days from the balance")
            .Produces<LeaveRequestResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(PermissionCatalog.LeaveApprove);

        requests.MapPost("/{id:guid}/reject", async (Guid id, RejectLeaveRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                LeaveRequest leaveRequest = await db.LeaveRequests.FirstOrDefaultAsync(r => r.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(LeaveRequest), id);
                if (leaveRequest.Status != LeaveRequestStatus.Pending)
                {
                    throw new InvalidStateTransitionException(
                        $"Leave request '{id}' is {leaveRequest.Status}; only Pending requests can be rejected.");
                }
                await RequireActiveEmployeeAsync(db, request.ReviewerId, ct);
                leaveRequest.Status = LeaveRequestStatus.Rejected;
                leaveRequest.ReviewedById = request.ReviewerId;
                leaveRequest.ReviewedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
                return TypedResults.Ok(ToResponse(leaveRequest));
            })
            .WithSummary("Reject a Pending request")
            .Produces<LeaveRequestResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.LeaveApprove);

        requests.MapPost("/{id:guid}/cancel", async (Guid id, CancelLeaveRequest request, ILeaveService service, CancellationToken ct) =>
            {
                Validate(request);
                return TypedResults.Ok(ToResponse(await service.CancelAsync(id, request.CancelledById, ct)));
            })
            .WithSummary("Cancel a Pending or Approved request (approved days are restored); records who cancelled")
            .Produces<LeaveRequestResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        MapLeavePolicies(routes);

        return routes;
    }

    private static void MapLeavePolicies(IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder policies = routes.MapGroup("/api/leave-policies").WithTags("Leave");

        policies.MapGet("/", async (Guid? leaveTypeId, ILeavePolicyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(leaveTypeId, ct)))
            .WithSummary("List tenant-configured leave policies, optionally for one leave type")
            .Produces<IReadOnlyList<LeavePolicyDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        policies.MapPost("/", async (LeavePolicyBody body, ILeavePolicyService service, CancellationToken ct) =>
            {
                LeavePolicyDto created = await service.CreateAsync(new LeavePolicyInput(
                    body.LeaveTypeId, body.DesignationId, body.AccrualDaysPerYear, body.MaxCarryForwardDays, body.MaxBalanceDays), ct);
                return Results.Created($"/api/leave-policies/{created.Id}", created);
            })
            .WithSummary("Define a leave policy for a leave type, optionally narrowed to a designation")
            .Produces<LeavePolicyDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.LeaveManage);

        policies.MapPut("/{id:guid}", async (Guid id, LeavePolicyBody body, ILeavePolicyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateAsync(id, new LeavePolicyInput(
                    body.LeaveTypeId, body.DesignationId, body.AccrualDaysPerYear, body.MaxCarryForwardDays, body.MaxBalanceDays), ct)))
            .Produces<LeavePolicyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.LeaveManage);

        policies.MapDelete("/{id:guid}", async (Guid id, ILeavePolicyService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.LeaveManage);
    }

    private static LeaveTypeResponse ToResponse(LeaveType t) => new(t.Id, t.Name, t.DefaultDaysPerYear, t.IsPaid);

    private static LeaveBalanceResponse ToResponse(LeaveBalance b) => new(b.Id, b.EmployeeId, b.LeaveTypeId, b.Year, b.Balance, b.Used);

    private static LeaveRequestResponse ToResponse(LeaveRequest r) =>
        new(r.Id, r.EmployeeId, r.LeaveTypeId, r.StartDate, r.EndDate, r.Days, r.Reason, r.Status,
            r.ReviewedById, r.ReviewedAt, r.CancelledById, r.CancelledAt);
}

public sealed record LeavePolicyBody(
    [property: Required] Guid LeaveTypeId,
    Guid? DesignationId,
    [property: Range(0, 366)] decimal AccrualDaysPerYear,
    [property: Range(0, 366)] decimal MaxCarryForwardDays,
    [property: Range(0, 366)] decimal MaxBalanceDays);
