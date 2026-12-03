using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

public sealed record GetOrCreateDraftRequest(
    [property: Required] Guid EmployeeId,
    [property: Required] DateOnly WeekStart);

public sealed record AddOrUpdateEntryRequest(
    [property: Required] Guid ProjectId,
    Guid? TaskId,
    [property: Required] DateOnly WorkDate,
    [property: Range(0.01, 24)] decimal Hours,
    [property: MaxLength(1000)] string? Notes);

public sealed record ApproveTimesheetRequest([property: Required] Guid ApproverId);

public sealed record RejectTimesheetRequest(
    [property: Required] Guid ApproverId,
    [property: Required, MinLength(1), MaxLength(1000)] string Reason);

public sealed record TimesheetEntryResponse(
    Guid Id, Guid TimesheetId, Guid ProjectId, Guid? TaskId, DateOnly WorkDate, decimal Hours, string? Notes);

public sealed record TimesheetResponse(
    Guid Id, Guid EmployeeId, DateOnly WeekStartDate, TimesheetStatus Status, DateTimeOffset? SubmittedAt,
    Guid? ApprovedById, Guid? RejectedById, string? RejectionReason, IReadOnlyList<TimesheetEntryResponse> Entries);

public sealed record TimesheetListItemResponse(
    Guid Id, Guid EmployeeId, DateOnly WeekStartDate, TimesheetStatus Status, DateTimeOffset? SubmittedAt, decimal TotalHours);

public sealed record ProjectHoursResponse(Guid ProjectId, decimal Hours);

public sealed record TimesheetSummaryResponse(Guid TimesheetId, decimal TotalHours, IReadOnlyList<ProjectHoursResponse> HoursByProject);

public static class TimesheetEndpoints
{
    public static IEndpointRouteBuilder MapTimesheetEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/timesheets").WithTags("Timesheets");

        group.MapPost("/draft", async (GetOrCreateDraftRequest request, ITimesheetService service, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Timesheet sheet = await service.GetOrCreateDraftAsync(request.EmployeeId, request.WeekStart, ct);
                return TypedResults.Ok(await ToResponseAsync(db, sheet, ct));
            })
            .WithSummary("Get or create the draft timesheet for an employee and week (weekStart must be a Monday)")
            .Produces<TimesheetResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/", async (
                Guid? employeeId, TimesheetStatus? status, DateOnly? weekStart, int? page, int? pageSize,
                PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                IQueryable<Timesheet> query = db.Timesheets.AsNoTracking();
                if (employeeId is Guid employee) query = query.Where(t => t.EmployeeId == employee);
                if (status is TimesheetStatus sheetStatus) query = query.Where(t => t.Status == sheetStatus);
                if (weekStart is DateOnly week) query = query.Where(t => t.WeekStartDate == week);

                IQueryable<TimesheetListItemResponse> projected = query
                    .OrderByDescending(t => t.WeekStartDate).ThenBy(t => t.Id)
                    .Select(t => new TimesheetListItemResponse(
                        t.Id, t.EmployeeId, t.WeekStartDate, t.Status, t.SubmittedAt,
                        db.TimesheetEntries.Where(e => e.TimesheetId == t.Id).Sum(e => (decimal?)e.Hours) ?? 0m));
                int total = await query.CountAsync(ct);
                List<TimesheetListItemResponse> items = await projected.Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct);
                return TypedResults.Ok(new PagedResponse<TimesheetListItemResponse>(items, total, paging.Page, paging.PageSize));
            })
            .WithSummary("List timesheets filtered by employeeId, status and weekStart (paged, newest week first)")
            .Produces<PagedResponse<TimesheetListItemResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Timesheet sheet = await db.Timesheets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Timesheet), id);
                return TypedResults.Ok(await ToResponseAsync(db, sheet, ct));
            })
            .WithSummary("Get a timesheet with its entries")
            .Produces<TimesheetResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/{id:guid}/entries", async (Guid id, AddOrUpdateEntryRequest request, ITimesheetService service, CancellationToken ct) =>
            {
                TimesheetEntry entry = await service.AddOrUpdateEntryAsync(
                    id, request.ProjectId, request.TaskId, request.WorkDate, request.Hours, request.Notes, ct);
                return TypedResults.Ok(ToResponse(entry));
            })
            .WithSummary("Add an entry, or update the entry for the same project, task and day (Draft/Rejected sheets only)")
            .Produces<TimesheetEntryResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapDelete("/{id:guid}/entries/{entryId:guid}", async (Guid id, Guid entryId, ITimesheetService service, CancellationToken ct) =>
            {
                await service.RemoveEntryAsync(id, entryId, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Remove an entry from a timesheet")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/{id:guid}/submit", async (Guid id, ITimesheetService service, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Timesheet sheet = await service.SubmitAsync(id, ct);
                return TypedResults.Ok(await ToResponseAsync(db, sheet, ct));
            })
            .WithSummary("Submit a Draft or Rejected timesheet (needs at least one entry)")
            .Produces<TimesheetResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/{id:guid}/approve", async (Guid id, ApproveTimesheetRequest request, ITimesheetService service, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Timesheet sheet = await service.ApproveAsync(id, request.ApproverId, ct);
                return TypedResults.Ok(await ToResponseAsync(db, sheet, ct));
            })
            .WithSummary("Approve a submitted timesheet (approver must be another active employee)")
            .Produces<TimesheetResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.TimesheetsApprove);

        group.MapPost("/{id:guid}/reject", async (Guid id, RejectTimesheetRequest request, ITimesheetService service, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Timesheet sheet = await service.RejectAsync(id, request.ApproverId, request.Reason, ct);
                return TypedResults.Ok(await ToResponseAsync(db, sheet, ct));
            })
            .WithSummary("Reject a submitted timesheet with a reason")
            .Produces<TimesheetResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.TimesheetsApprove);

        group.MapGet("/{id:guid}/summary", async (Guid id, ITimesheetService service, CancellationToken ct) =>
            {
                TimesheetWeeklySummary summary = await service.GetWeeklySummaryAsync(id, ct);
                return TypedResults.Ok(new TimesheetSummaryResponse(
                    summary.TimesheetId,
                    summary.TotalHours,
                    summary.HoursByProject.Select(p => new ProjectHoursResponse(p.ProjectId, p.Hours)).ToList()));
            })
            .WithSummary("Weekly summary: total hours and hours per project")
            .Produces<TimesheetSummaryResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        return routes;
    }

    private static async Task<TimesheetResponse> ToResponseAsync(PeopleHubDbContext db, Timesheet sheet, CancellationToken ct)
    {
        List<TimesheetEntry> entries = await db.TimesheetEntries.AsNoTracking()
            .Where(e => e.TimesheetId == sheet.Id)
            .OrderBy(e => e.WorkDate)
            .ToListAsync(ct);
        return new TimesheetResponse(
            sheet.Id, sheet.EmployeeId, sheet.WeekStartDate, sheet.Status, sheet.SubmittedAt, sheet.ApprovedById,
            sheet.RejectedById, sheet.RejectionReason, entries.Select(ToResponse).ToList());
    }

    private static TimesheetEntryResponse ToResponse(TimesheetEntry e) =>
        new(e.Id, e.TimesheetId, e.ProjectId, e.TaskId, e.WorkDate, e.Hours, e.Notes);
}
