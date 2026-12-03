using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Services;
using static PeopleHub.Api.Endpoints.EndpointSupport;

namespace PeopleHub.Api.Endpoints;

public sealed record SetSalaryStructureRequest(
    [property: Required] DateOnly EffectiveFrom,
    [property: Range(0, 1_000_000_000)] decimal BaseSalary,
    [property: Range(0, 1_000_000_000)] decimal Allowances,
    [property: Range(0, 1_000_000_000)] decimal Deductions,
    [property: Range(0, 1, ErrorMessage = "TaxRate must be a fraction between 0 and 1.")] decimal TaxRate,
    [property: StringLength(3, MinimumLength = 3, ErrorMessage = "Currency must be a 3-letter code.")] string Currency = "USD");

public sealed record SalaryStructureResponse(
    Guid Id, Guid EmployeeId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string Currency,
    decimal BaseSalary, decimal Allowances, decimal Deductions, decimal TaxRate);

public sealed record RunPayrollRequest(
    [property: Range(1, 9999)] int Year,
    [property: Range(1, 12)] int Month);

public sealed record PayrollRunResponse(
    Guid Id, DateOnly PeriodStart, DateOnly PeriodEnd, PayrollRunStatus Status, decimal TotalGross, decimal TotalNet,
    DateTimeOffset? ProcessedAt, int PayslipCount);

public sealed record PayslipResponse(
    Guid Id, Guid PayrollRunId, Guid EmployeeId, decimal Gross, decimal Deductions, decimal Tax, decimal Net, PayslipStatus Status);

public static class PayrollEndpoints
{
    public static IEndpointRouteBuilder MapPayrollEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder runs = routes.MapGroup("/api/payroll/runs").WithTags("Payroll");

        routes.MapGet("/api/employees/{employeeId:guid}/salary-structures", async (
                Guid employeeId, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                await RequireExistsAsync(db.Employees, employeeId, nameof(Employee), ct);
                IQueryable<SalaryStructure> query = db.SalaryStructures.AsNoTracking()
                    .Where(s => s.EmployeeId == employeeId)
                    .OrderByDescending(s => s.EffectiveFrom).ThenBy(s => s.Id);
                return TypedResults.Ok(await ToPagedAsync(query, paging, ToResponse, ct));
            })
            .WithTags("Payroll")
            .WithSummary("Salary structures of an employee, newest first (paged)")
            .Produces<PagedResponse<SalaryStructureResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        routes.MapPost("/api/employees/{employeeId:guid}/salary-structures", async (
                Guid employeeId, SetSalaryStructureRequest request, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                await RequireExistsAsync(db.Employees, employeeId, nameof(Employee), ct);

                // The previously open structure ends the day before the new one starts.
                List<SalaryStructure> open = await db.SalaryStructures
                    .Where(s => s.EmployeeId == employeeId && s.EffectiveTo == null)
                    .ToListAsync(ct);
                if (open.Any(s => s.EffectiveFrom >= request.EffectiveFrom))
                {
                    throw new InvalidStateTransitionException(
                        "A salary structure effective on or after that date already exists; choose a later effective date.");
                }
                foreach (SalaryStructure previous in open)
                {
                    previous.EffectiveTo = request.EffectiveFrom.AddDays(-1);
                }

                var structure = new SalaryStructure
                {
                    EmployeeId = employeeId,
                    EffectiveFrom = request.EffectiveFrom,
                    Currency = request.Currency.ToUpperInvariant(),
                    BaseSalary = request.BaseSalary,
                    Allowances = request.Allowances,
                    Deductions = request.Deductions,
                    TaxRate = request.TaxRate,
                };
                db.SalaryStructures.Add(structure);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/employees/{employeeId}/salary-structures", ToResponse(structure));
            })
            .WithTags("Payroll")
            .WithSummary("Set a new salary structure for an employee (closes the currently open one)")
            .Produces<SalaryStructureResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        runs.MapPost("/", async (RunPayrollRequest request, IPayrollService service, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Validate(request);
                PayrollRun run = await service.RunPayrollAsync(request.Year, request.Month, ct);
                int count = await db.Payslips.CountAsync(p => p.PayrollRunId == run.Id, ct);
                return TypedResults.Created($"/api/payroll/runs/{run.Id}", ToResponse(run, count));
            })
            .WithSummary("Run payroll for a calendar month (409 if a non-cancelled run already exists)")
            .Produces<PayrollRunResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        runs.MapGet("/", async (int? year, PayrollRunStatus? status, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                IQueryable<PayrollRun> query = db.PayrollRuns.AsNoTracking();
                if (year is int periodYear) query = query.Where(r => r.PeriodStart.Year == periodYear);
                if (status is PayrollRunStatus runStatus) query = query.Where(r => r.Status == runStatus);
                IQueryable<PayrollRun> ordered = query.OrderByDescending(r => r.PeriodStart).ThenBy(r => r.Id);
                int total = await ordered.CountAsync(ct);
                List<PayrollRunResponse> items = await ordered.Skip(paging.Skip).Take(paging.PageSize)
                    .Select(r => new PayrollRunResponse(
                        r.Id, r.PeriodStart, r.PeriodEnd, r.Status, r.TotalGross, r.TotalNet, r.ProcessedAt,
                        db.Payslips.Count(p => p.PayrollRunId == r.Id)))
                    .ToListAsync(ct);
                return TypedResults.Ok(new PagedResponse<PayrollRunResponse>(items, total, paging.Page, paging.PageSize));
            })
            .WithSummary("List payroll runs, newest period first; filter by year and status (paged)")
            .Produces<PagedResponse<PayrollRunResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        runs.MapGet("/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PayrollRun run = await db.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(PayrollRun), id);
                return TypedResults.Ok(ToResponse(run, await db.Payslips.CountAsync(p => p.PayrollRunId == id, ct)));
            })
            .WithSummary("Get a payroll run")
            .Produces<PayrollRunResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        runs.MapGet("/{id:guid}/payslips", async (Guid id, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                await RequireExistsAsync(db.PayrollRuns, id, nameof(PayrollRun), ct);
                IQueryable<Payslip> query = db.Payslips.AsNoTracking()
                    .Where(p => p.PayrollRunId == id).OrderBy(p => p.EmployeeId);
                return TypedResults.Ok(await ToPagedAsync(query, paging, ToResponse, ct));
            })
            .WithSummary("Payslips of a payroll run (paged)")
            .Produces<PagedResponse<PayslipResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        routes.MapGet("/api/employees/{employeeId:guid}/payslips", async (
                Guid employeeId, int? page, int? pageSize, PeopleHubDbContext db, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                await RequireExistsAsync(db.Employees, employeeId, nameof(Employee), ct);
                IQueryable<Payslip> query = db.Payslips.AsNoTracking()
                    .Where(p => p.EmployeeId == employeeId)
                    .OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id);
                return TypedResults.Ok(await ToPagedAsync(query, paging, ToResponse, ct));
            })
            .WithTags("Payroll")
            .WithSummary("Payslips of an employee, newest first (paged)")
            .Produces<PagedResponse<PayslipResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        routes.MapGet("/api/payslips/{id:guid}", async (Guid id, PeopleHubDbContext db, CancellationToken ct) =>
            {
                Payslip payslip = await db.Payslips.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(Payslip), id);
                return TypedResults.Ok(ToResponse(payslip));
            })
            .WithTags("Payroll")
            .WithSummary("Get a payslip")
            .Produces<PayslipResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.PayrollManage);

        return routes;
    }

    private static SalaryStructureResponse ToResponse(SalaryStructure s) =>
        new(s.Id, s.EmployeeId, s.EffectiveFrom, s.EffectiveTo, s.Currency, s.BaseSalary, s.Allowances, s.Deductions, s.TaxRate);

    private static PayrollRunResponse ToResponse(PayrollRun r, int payslipCount) =>
        new(r.Id, r.PeriodStart, r.PeriodEnd, r.Status, r.TotalGross, r.TotalNet, r.ProcessedAt, payslipCount);

    private static PayslipResponse ToResponse(Payslip p) =>
        new(p.Id, p.PayrollRunId, p.EmployeeId, p.Gross, p.Deductions, p.Tax, p.Net, p.Status);
}
