using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Attendance;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

public sealed record AttendanceEmployeeRequest([property: Required] Guid EmployeeId);

public sealed record AttendanceCorrectionRequest(
    DateTimeOffset? CheckIn, DateTimeOffset? CheckOut, AttendanceStatus? Status,
    [property: Required, MinLength(1), MaxLength(1000)] string Reason,
    Guid? ReviewerId = null);

public sealed record CorrectionRequestBody(
    [property: Required] Guid EmployeeId,
    [property: Required] DateOnly Date,
    DateTimeOffset? RequestedCheckIn,
    DateTimeOffset? RequestedCheckOut,
    [property: Required, MinLength(1), MaxLength(1000)] string Reason);

/// <summary>ReviewerId is optional when the caller has an employee_id claim; with Auth disabled it is required.</summary>
public sealed record CorrectionReviewBody(
    Guid? ReviewerId,
    [property: MaxLength(1000)] string? Note);

public sealed record HolidayBody(
    [property: Required] DateOnly Date,
    [property: Required, MinLength(1), MaxLength(200)] string Name,
    [property: MaxLength(100)] string? Location);

public static class AttendanceReviewer
{
    /// <summary>
    /// The reviewer is the caller's employee_id claim. A body reviewerId that differs from the claim is refused (403).
    /// With no claim and Auth disabled the body value is used; with Auth enabled and no claim the call is refused.
    /// </summary>
    public static Guid Resolve(HttpContext http, Guid? bodyReviewerId)
    {
        if (Guid.TryParse(http.User.FindFirst("employee_id")?.Value, out Guid claimId))
        {
            if (bodyReviewerId is Guid supplied && supplied != claimId)
            {
                throw new UnauthorizedAccessException("reviewerId does not match the authenticated employee.");
            }
            return claimId;
        }
        if (http.RequestServices.GetService<PeopleHub.Api.Auth.AuthOptions>() is not { Enabled: false })
        {
            throw new UnauthorizedAccessException("The caller is not linked to an employee (missing employee_id claim).");
        }
        return bodyReviewerId ?? throw new PeopleHub.Data.Modules.Attendance.InvalidAttendanceException("Field 'reviewerId' is required when authentication is disabled.");
    }
}

public static class AttendanceEndpoints
{
    public static IEndpointRouteBuilder MapAttendanceEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/attendance").WithTags("Attendance");

        group.MapPost("/check-in", async (AttendanceEmployeeRequest request, IAttendanceService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CheckInAsync(request.EmployeeId, ct)))
            .WithSummary("Check in now (UTC). 409 if an open check-in exists or today is already recorded")
            .Produces<AttendanceDayDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/check-out", async (AttendanceEmployeeRequest request, IAttendanceService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CheckOutAsync(request.EmployeeId, ct)))
            .WithSummary("Check out of the open check-in (supports overnight shifts). 409 if none is open")
            .Produces<AttendanceDayDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{employeeId:guid}/daily", async (Guid employeeId, DateOnly? date, IAttendanceService service, TimeProvider time, CancellationToken ct) =>
            {
                DateOnly day = date ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
                AttendanceDayDto? record = await service.GetDailyAsync(employeeId, day, ct);
                return record is null
                    ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Resource not found",
                        detail: $"No attendance recorded for employee '{employeeId}' on {day:yyyy-MM-dd}.")
                    : Results.Ok(record);
            })
            .WithSummary("Attendance for one day (defaults to today, UTC)")
            .Produces<AttendanceDayDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{employeeId:guid}/monthly", async (Guid employeeId, int year, int month, IAttendanceService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetMonthlySummaryAsync(employeeId, year, month, ct)))
            .WithSummary("Monthly attendance summary with total and overtime hours")
            .Produces<AttendanceMonthlySummaryDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{employeeId:guid}/history", async (
                Guid employeeId, DateOnly? from, DateOnly? to, int? page, int? pageSize, IAttendanceService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                PagedResult<AttendanceDayDto> result = await service.GetHistoryAsync(employeeId, from, to, paging.Page, paging.PageSize, ct);
                return TypedResults.Ok(new PagedResponse<AttendanceDayDto>(result.Items, result.TotalCount, result.Page, result.PageSize));
            })
            .WithSummary("Paged attendance history, newest first")
            .Produces<PagedResponse<AttendanceDayDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/records/{id:guid}/correction", async (Guid id, AttendanceCorrectionRequest request, IAttendanceService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                var correction = new AttendanceCorrection(request.CheckIn, request.CheckOut, request.Status, request.Reason, request.ReviewerId);
                return TypedResults.Ok(await service.CorrectAsync(id, correction, ct));
            })
            .WithSummary("Apply a manager correction to an attendance record (recorded in the audit log)")
            .Produces<AttendanceDayDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.ManagerOrAbove);

        group.MapPost("/corrections", async (CorrectionRequestBody body, IAttendanceService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var input = new AttendanceCorrectionRequestInput(body.EmployeeId, body.Date, body.RequestedCheckIn, body.RequestedCheckOut, body.Reason);
                AttendanceCorrectionDto created = await service.RequestCorrectionAsync(input, ct);
                return Results.Created($"/api/attendance/corrections/{created.Id}", created);
            })
            .WithSummary("Employee requests a correction of a day's check-in/out")
            .Produces<AttendanceCorrectionDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/corrections", async (
                Guid? employeeId, AttendanceCorrectionStatus? status, int? page, int? pageSize, IAttendanceService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                PagedResult<AttendanceCorrectionDto> result = await service.GetCorrectionsAsync(employeeId, status, paging.Page, paging.PageSize, ct);
                return TypedResults.Ok(new PagedResponse<AttendanceCorrectionDto>(result.Items, result.TotalCount, result.Page, result.PageSize));
            })
            .WithSummary("Correction history, newest first; filter by employee and status")
            .Produces<PagedResponse<AttendanceCorrectionDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/corrections/{id:guid}", async (Guid id, IAttendanceService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetCorrectionAsync(id, ct)))
            .WithSummary("One correction request")
            .Produces<AttendanceCorrectionDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/corrections/{id:guid}/approve", async (Guid id, CorrectionReviewBody body, HttpContext http, IAttendanceService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                return TypedResults.Ok(await service.ApproveCorrectionAsync(id, AttendanceReviewer.Resolve(http, body.ReviewerId), body.Note, ct));
            })
            .WithSummary("Approve a pending correction and apply it to the attendance record (reviewer cannot be the requester)")
            .Produces<AttendanceCorrectionDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.ManagerOrAbove);

        group.MapPost("/corrections/{id:guid}/reject", async (Guid id, CorrectionReviewBody body, HttpContext http, IAttendanceService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                return TypedResults.Ok(await service.RejectCorrectionAsync(id, AttendanceReviewer.Resolve(http, body.ReviewerId), body.Note ?? string.Empty, ct));
            })
            .WithSummary("Reject a pending correction; a note is required")
            .Produces<AttendanceCorrectionDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.ManagerOrAbove);

        MapHolidays(app);

        group.MapGet("/report", async (
                DateOnly from, DateOnly to, Guid? departmentId, int? page, int? pageSize, string? format,
                IAttendanceService service, CancellationToken ct) =>
            {
                if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
                {
                    IReadOnlyList<AttendanceReportRow> all = await service.GetReportAllAsync(from, to, departmentId, ct);
                    return Results.File(Encoding.UTF8.GetBytes(ToCsv(all)), "text/csv", $"attendance-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
                }
                if (!string.IsNullOrEmpty(format) && !string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidAttendanceException("Query parameter 'format' must be 'json' or 'csv'.");
                }

                PageRequest paging = PageRequest.From(page, pageSize);
                PagedResult<AttendanceReportRow> result = await service.GetReportAsync(from, to, departmentId, paging.Page, paging.PageSize, ct);
                return Results.Ok(new PagedResponse<AttendanceReportRow>(result.Items, result.TotalCount, result.Page, result.PageSize));
            })
            .WithSummary("Attendance report for a date range (max 366 days), optional department filter; ?format=csv exports all rows")
            .Produces<PagedResponse<AttendanceReportRow>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.ManagerOrAbove);

        return app;
    }

    private static void MapHolidays(IEndpointRouteBuilder app)
    {
        RouteGroupBuilder holidays = app.MapGroup("/api/holidays").WithTags("Holidays");

        holidays.MapGet("/", async (int? year, IHolidayService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(year, ct)))
            .WithSummary("List holidays, optionally for one year")
            .Produces<IReadOnlyList<HolidayDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        holidays.MapGet("/{id:guid}", async (Guid id, IHolidayService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .Produces<HolidayDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        holidays.MapPost("/", async (HolidayBody body, IHolidayService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                HolidayDto created = await service.CreateAsync(new HolidayInput(body.Date, body.Name, body.Location), ct);
                return Results.Created($"/api/holidays/{created.Id}", created);
            })
            .WithSummary("Create a holiday (one per date)")
            .Produces<HolidayDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.HrOrAdmin);

        holidays.MapPut("/{id:guid}", async (Guid id, HolidayBody body, IHolidayService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                return TypedResults.Ok(await service.UpdateAsync(id, new HolidayInput(body.Date, body.Name, body.Location), ct));
            })
            .Produces<HolidayDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.HrOrAdmin);

        holidays.MapDelete("/{id:guid}", async (Guid id, IHolidayService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.HrOrAdmin);
    }

    private static string ToCsv(IReadOnlyList<AttendanceReportRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append("EmployeeCode,EmployeeName,Date,CheckInUtc,CheckOutUtc,Status,WorkingHours,OvertimeHours\r\n");
        foreach (AttendanceReportRow r in rows)
        {
            sb.Append(Cell(r.EmployeeCode)).Append(',')
              .Append(Cell(r.EmployeeName)).Append(',')
              .Append(r.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
              .Append(r.CheckIn?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append(',')
              .Append(r.CheckOut?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append(',')
              .Append(r.Status).Append(',')
              .Append(r.WorkingHours?.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
              .Append(r.OvertimeHours?.ToString("0.00", CultureInfo.InvariantCulture)).Append("\r\n");
        }
        return sb.ToString();
    }

    // Quotes per RFC 4180 and neutralises spreadsheet formula injection.
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
