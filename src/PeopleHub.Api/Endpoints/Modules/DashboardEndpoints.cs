using System.Security.Claims;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Modules.Dashboards;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Providers;

namespace PeopleHub.Api.Endpoints.Modules;

public static class DashboardEndpoints
{
    private const string EmployeeIdClaim = "employee_id";

    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/dashboard").WithTags("Dashboards");

        group.MapGet("/hr", async (IDashboardService svc, CancellationToken ct) => Results.Ok(await svc.GetHrAsync(ct)))
            .WithSummary("HR dashboard: headcount, joiners, leave today, pending approvals, departments, 14-day attendance trend")
            .Produces<HrDashboard>()
            .RequireAuthorization(PermissionCatalog.DashboardsHrView);

        group.MapGet("/employee/{employeeId:guid}", async (
                Guid employeeId, ClaimsPrincipal user, AuthOptions auth, IPermissionResolver permissions, IDashboardService svc, CancellationToken ct) =>
            {
                // Net pay is shown only when the caller's employee_id claim matches. With Auth disabled the dashboard stays
                // open to anyone (no identity to enforce), but no caller can match, so net pay is never exposed.
                bool isOwner = ClaimEquals(user, employeeId);
                bool isHr = await HasDashboardsHrView(user, permissions, ct);
                if (auth.Enabled && !isOwner && !isHr)
                {
                    throw new UnauthorizedAccessException("Only the employee, HR or Admin can view this dashboard.");
                }
                // Net pay is private to the owner; HR/Admin viewing someone else's dashboard do not receive it.
                return Results.Ok(await svc.GetEmployeeAsync(employeeId, includePayslipNet: isOwner, ct));
            })
            .WithSummary("Employee dashboard: attendance, leave balances, open tasks, pending timesheets, latest payslip (net for the owner only), unread notifications")
            .Produces<EmployeeDashboard>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/manager/{managerId:guid}", async (
                Guid managerId, ClaimsPrincipal user, AuthOptions auth, IPermissionResolver permissions, IDashboardService svc, CancellationToken ct) =>
            {
                bool isHr = await HasDashboardsHrView(user, permissions, ct);
                if (auth.Enabled && !isHr && !ClaimEquals(user, managerId))
                {
                    throw new UnauthorizedAccessException("Managers can only view their own dashboard.");
                }
                return Results.Ok(await svc.GetManagerAsync(managerId, ct));
            })
            .WithSummary("Manager dashboard: team, attendance today, pending approvals, project progress, task completion")
            .Produces<ManagerDashboard>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/finance", async (IDashboardService svc, CancellationToken ct) => Results.Ok(await svc.GetFinanceAsync(ct)))
            .WithSummary("Finance dashboard: latest payroll run, pending payroll approvals, expense reimbursements pending")
            .Produces<FinanceDashboard>()
            .RequireAuthorization(PermissionCatalog.DashboardsFinanceView);

        return routes;
    }

    private static bool ClaimEquals(ClaimsPrincipal user, Guid employeeId) =>
        Guid.TryParse(user.FindFirst(EmployeeIdClaim)?.Value, out Guid claimed) && claimed == employeeId;

    private static async Task<bool> HasDashboardsHrView(ClaimsPrincipal user, IPermissionResolver permissions, CancellationToken ct)
    {
        if (!Guid.TryParse(user.FindFirst(PermissionAuthorizationHandler.RoleIdClaimType)?.Value, out var roleId)
            || !Guid.TryParse(user.FindFirst(HttpCurrentTenantService.TenantClaimType)?.Value, out var tenantId))
        {
            return false;
        }
        var granted = await permissions.GetPermissionsAsync(tenantId, roleId, ct);
        return granted.Contains(PermissionCatalog.DashboardsHrView);
    }
}
