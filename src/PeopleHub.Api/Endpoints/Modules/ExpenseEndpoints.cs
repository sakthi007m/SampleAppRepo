using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Expenses;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

public sealed record ExpenseSubmitRequest(
    Guid? EmployeeId,
    [property: Required, MaxLength(100)] string Category,
    decimal Amount,
    [property: Required, StringLength(3, MinimumLength = 3)] string Currency,
    DateOnly ExpenseDate,
    [property: MaxLength(900)] string? Description,
    [property: MaxLength(500)] string? ReceiptReference);

public sealed record ExpenseRejectRequest([property: Required, MinLength(1), MaxLength(500)] string Reason);

public static class ExpenseEndpoints
{
    public const string IdempotencyHeader = "Idempotency-Key";

    public static IEndpointRouteBuilder MapExpenseEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/expenses").WithTags("Expenses");

        group.MapPost("/", async (ExpenseSubmitRequest request, HttpContext http, IExpenseService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                Guid actor = ModuleCallerContext.GetActorId(http);
                Guid employeeId = request.EmployeeId ?? actor;
                if (employeeId != actor && !ModuleCallerContext.IsHrOrAdmin(http))
                {
                    throw new UnauthorizedAccessException("Expense claims can only be submitted for yourself.");
                }

                ExpenseDto created = await service.SubmitAsync(new SubmitExpenseCommand(
                    employeeId, request.Category, request.Amount, request.Currency, request.ExpenseDate,
                    request.Description, request.ReceiptReference), ct);
                return TypedResults.Created($"/api/expenses/{created.Id}", created);
            })
            .WithSummary("Submit an expense claim (receipt reference required above the configured threshold)")
            .Produces<ExpenseDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/", async (
                Guid? employeeId, ExpenseStatus? status, string? category, DateOnly? from, DateOnly? to, int? page, int? pageSize,
                IExpenseService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                var result = await service.ListAsync(new ExpenseFilter(employeeId, status, category, from, to), paging.Page, paging.PageSize, ct);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(result));
            })
            .WithSummary("List expenses filtered by employee, status, category and date range (paged; managers and above)")
            .Produces<PagedResponse<ExpenseDto>>()
            .RequireAuthorization(PermissionCatalog.ExpensesApprove);

        group.MapGet("/mine", async (ExpenseStatus? status, int? page, int? pageSize, HttpContext http, IExpenseService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                Guid actor = ModuleCallerContext.GetActorId(http);
                var result = await service.ListAsync(new ExpenseFilter(EmployeeId: actor, Status: status), paging.Page, paging.PageSize, ct);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(result));
            })
            .WithSummary("List the caller's own expense claims (paged)")
            .Produces<PagedResponse<ExpenseDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, IExpenseService service, CancellationToken ct) =>
            {
                ExpenseDto expense = await service.GetAsync(id, ct);
                bool allowed = expense.EmployeeId == ModuleCallerContext.GetActorId(http) || ModuleCallerContext.IsManagerOrAbove(http);
                if (!allowed)
                {
                    throw new UnauthorizedAccessException("You can only view your own expense claims.");
                }
                return TypedResults.Ok(expense);
            })
            .WithSummary("Get an expense claim (owner, or manager and above)")
            .Produces<ExpenseDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/{id:guid}/history", async (Guid id, HttpContext http, IExpenseService service, CancellationToken ct) =>
            {
                ExpenseDto expense = await service.GetAsync(id, ct);
                bool allowed = expense.EmployeeId == ModuleCallerContext.GetActorId(http) || ModuleCallerContext.IsManagerOrAbove(http);
                if (!allowed)
                {
                    throw new UnauthorizedAccessException("You can only view the history of your own expense claims.");
                }
                return TypedResults.Ok(await service.GetHistoryAsync(id, ct));
            })
            .WithSummary("Approval trail of an expense (owner, or manager and above)")
            .Produces<IReadOnlyList<ExpenseHistoryEntry>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/{id:guid}/approve", async (Guid id, HttpContext http, IExpenseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ApproveAsync(id, ModuleCallerContext.GetActorId(http), ct)))
            .WithSummary("Approve a submitted expense (approver is the caller; not the claimant)")
            .Produces<ExpenseDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.ExpensesApprove);

        group.MapPost("/{id:guid}/reject", async (Guid id, ExpenseRejectRequest request, HttpContext http, IExpenseService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.RejectAsync(id, ModuleCallerContext.GetActorId(http), request.Reason, ct));
            })
            .WithSummary("Reject a submitted expense with a reason")
            .Produces<ExpenseDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.ExpensesApprove);

        group.MapPost("/{id:guid}/reimburse", async (Guid id, HttpContext http, IExpenseService service, CancellationToken ct) =>
            {
                string? key = http.Request.Headers[IdempotencyHeader].FirstOrDefault();
                ExpenseReimbursementResult result = await service.ReimburseAsync(id, ModuleCallerContext.GetActorId(http), key, ct);
                http.Response.Headers["Idempotent-Replayed"] = result.Replayed ? "true" : "false";
                return TypedResults.Ok(result.Expense);
            })
            .WithSummary("Mark an approved expense reimbursed; repeating with the same Idempotency-Key returns the same result")
            .Produces<ExpenseDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.ExpensesApprove);

        group.MapGet("/reports/summary", async (DateOnly? from, DateOnly? to, IExpenseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetSummaryAsync(from, to, ct)))
            .WithSummary("Totals by status and category per currency")
            .Produces<ExpenseSummaryReport>()
            .RequireAuthorization(PermissionCatalog.ExpensesApprove);

        group.MapGet("/reports/employees/{employeeId:guid}", async (Guid employeeId, DateOnly? from, DateOnly? to, IExpenseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetEmployeeReportAsync(employeeId, from, to, ct)))
            .WithSummary("Per-employee expense totals by status and currency")
            .Produces<ExpenseEmployeeReport>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.ExpensesApprove);

        return routes;
    }
}
