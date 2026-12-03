namespace PeopleHub.Data.Modules.Identity;

/// <summary>The four roles every tenant gets on creation. Matches the fixed role set the API's
/// JWT role claim and authorization policies already check for.</summary>
public static class DefaultRoles
{
    public const string Admin = "Admin";
    public const string HR = "HR";
    public const string Manager = "Manager";
    public const string Employee = "Employee";

    public static readonly IReadOnlyList<string> All = new[] { Admin, HR, Manager, Employee };
}

public sealed record CreateTenantRequest(string TenantName, string TenantSlug, string AdminEmail, string AdminPassword);

public sealed record CreateTenantResult(Guid TenantId, string TenantSlug, Guid AdminUserId);

public sealed record CreateUserRequest(string Email, string Password, string RoleName, Guid? EmployeeId);

public sealed record UserAccountSummary(Guid Id, string Email, string RoleName, Guid? EmployeeId, bool IsActive);

/// <summary>What the login endpoint needs to issue a JWT: which tenant, which user, which role.</summary>
public sealed record AuthenticatedUser(Guid TenantId, Guid UserId, Guid RoleId, string Email, string RoleName, Guid? EmployeeId);

public sealed record RoleSummary(Guid Id, string Name, bool IsSystemRole, IReadOnlyList<string> PermissionCodes);

public sealed record CreateRoleRequest(string Name, IReadOnlyList<string> PermissionCodes);

public sealed record UpdateRoleRequest(string? Name, IReadOnlyList<string> PermissionCodes);

public sealed record UpdateUserRoleRequest(Guid RoleId);

/// <summary>
/// The global permission catalog, seeded once (not per tenant) the first time any tenant is
/// created. Not yet enforced by the API's authorization policies - those still check the JWT role
/// claim (see PeopleHubPolicies) - this lays the real RBAC data model down so that switch is a
/// policy-definition change later, not a schema migration.
/// </summary>
public static class PermissionCatalog
{
    public sealed record Entry(string Code, string Description);

    public const string EmployeesRead = "employees.read";
    public const string EmployeesWrite = "employees.write";
    public const string LeaveRequest = "leave.request";
    public const string LeaveApprove = "leave.approve";
    public const string LeaveManage = "leave.manage";
    public const string PayrollManage = "payroll.manage";
    public const string ExpensesSubmit = "expenses.submit";
    public const string ExpensesApprove = "expenses.approve";
    public const string AssetsManage = "assets.manage";
    public const string PerformanceManage = "performance.manage";
    public const string RecruitmentManage = "recruitment.manage";
    public const string TasksManage = "tasks.manage";
    public const string AdminUsers = "admin.users";
    public const string AuditView = "audit.view";
    public const string AttendanceManage = "attendance.manage";
    public const string DepartmentsManage = "departments.manage";
    public const string DesignationsManage = "designations.manage";
    public const string HolidaysManage = "holidays.manage";
    public const string ProjectsManage = "projects.manage";
    public const string TimesheetsApprove = "timesheets.approve";
    public const string DashboardsHrView = "dashboards.hr.view";
    public const string DashboardsFinanceView = "dashboards.finance.view";
    public const string AdminRoles = "admin.roles";
    public const string NotificationsManage = "notifications.manage";
    public const string BenefitsManage = "benefits.manage";
    public const string HelpdeskManage = "helpdesk.manage";
    public const string SurveysManage = "surveys.manage";
    public const string OffboardingManage = "offboarding.manage";
    public const string WebhooksManage = "webhooks.manage";

    public static readonly IReadOnlyList<Entry> All = new[]
    {
        new Entry(EmployeesRead, "View employee records"),
        new Entry(EmployeesWrite, "Create and edit employee records"),
        new Entry(LeaveRequest, "Submit leave requests"),
        new Entry(LeaveApprove, "Approve or reject leave requests"),
        new Entry(LeaveManage, "Create and edit leave types/policies"),
        new Entry(PayrollManage, "Run payroll and view payslips"),
        new Entry(ExpensesSubmit, "Submit expense claims"),
        new Entry(ExpensesApprove, "Approve, reject and reimburse expenses"),
        new Entry(AssetsManage, "Assign, return and manage assets"),
        new Entry(PerformanceManage, "Manage goals and performance reviews"),
        new Entry(RecruitmentManage, "Manage job openings, candidates and offers"),
        new Entry(TasksManage, "Manage project tasks"),
        new Entry(AdminUsers, "Manage tenant users"),
        new Entry(AuditView, "View the audit log"),
        new Entry(AttendanceManage, "Manage attendance records and corrections"),
        new Entry(DepartmentsManage, "Create and edit departments"),
        new Entry(DesignationsManage, "Create and edit designations"),
        new Entry(HolidaysManage, "Create and edit the holiday calendar"),
        new Entry(ProjectsManage, "Create and edit projects"),
        new Entry(TimesheetsApprove, "Approve or reject timesheets"),
        new Entry(DashboardsHrView, "View the HR dashboard"),
        new Entry(DashboardsFinanceView, "View the finance dashboard"),
        new Entry(AdminRoles, "Create custom roles and manage permission grants"),
        new Entry(NotificationsManage, "Create notifications and manage another employee's notification preferences"),
        new Entry(BenefitsManage, "Manage benefit plans and enrollments"),
        new Entry(HelpdeskManage, "Assign and resolve helpdesk cases"),
        new Entry(SurveysManage, "Create, open and close surveys"),
        new Entry(OffboardingManage, "Manage offboarding checklists and tasks"),
        new Entry(WebhooksManage, "Manage webhook subscriptions and view delivery logs"),
    };
}

/// <summary>Which permissions each default role is granted, seeded once per new tenant.</summary>
public static class DefaultRolePermissions
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Map =
        new Dictionary<string, IReadOnlyList<string>>
        {
            [DefaultRoles.Admin] = PermissionCatalog.All.Select(p => p.Code).ToArray(),
            [DefaultRoles.HR] = new[]
            {
                PermissionCatalog.EmployeesRead, PermissionCatalog.EmployeesWrite, PermissionCatalog.LeaveApprove,
                PermissionCatalog.LeaveManage, PermissionCatalog.PayrollManage, PermissionCatalog.ExpensesApprove,
                PermissionCatalog.AssetsManage, PermissionCatalog.PerformanceManage, PermissionCatalog.RecruitmentManage,
                PermissionCatalog.TasksManage, PermissionCatalog.AdminUsers, PermissionCatalog.AuditView,
                PermissionCatalog.AttendanceManage, PermissionCatalog.DepartmentsManage, PermissionCatalog.DesignationsManage,
                PermissionCatalog.HolidaysManage, PermissionCatalog.ProjectsManage, PermissionCatalog.TimesheetsApprove,
                PermissionCatalog.DashboardsHrView, PermissionCatalog.DashboardsFinanceView,
                PermissionCatalog.NotificationsManage, PermissionCatalog.BenefitsManage, PermissionCatalog.HelpdeskManage,
                PermissionCatalog.SurveysManage, PermissionCatalog.OffboardingManage,
            },
            [DefaultRoles.Manager] = new[]
            {
                PermissionCatalog.EmployeesRead, PermissionCatalog.LeaveApprove, PermissionCatalog.ExpensesApprove,
                PermissionCatalog.TasksManage, PermissionCatalog.PerformanceManage, PermissionCatalog.TimesheetsApprove,
                PermissionCatalog.AttendanceManage,
            },
            [DefaultRoles.Employee] = new[]
            {
                PermissionCatalog.EmployeesRead, PermissionCatalog.LeaveRequest, PermissionCatalog.ExpensesSubmit,
                PermissionCatalog.TasksManage,
            },
        };
}
