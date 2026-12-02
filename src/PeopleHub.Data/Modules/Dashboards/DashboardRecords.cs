using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Modules.Dashboards;

public sealed record DepartmentHeadcount(Guid DepartmentId, string Department, int Headcount);

public sealed record AttendanceTrendPoint(DateOnly Date, int Present, int Remote, int HalfDay, int Absent);

public sealed record PendingApprovals(int Leave, int Timesheets, int Expenses)
{
    public int Total => Leave + Timesheets + Expenses;
}

public sealed record HrDashboard(
    DateOnly AsOf, int TotalEmployees, int ActiveEmployees, int NewJoinersLast30Days, int EmployeesOnLeaveToday,
    PendingApprovals PendingApprovals, IReadOnlyList<DepartmentHeadcount> DepartmentDistribution,
    IReadOnlyList<AttendanceTrendPoint> AttendanceTrend, int PendingOnboardingTasks = 0, int OverdueOnboardingTasks = 0);

public sealed record UpcomingHoliday(DateOnly Date, string Name, string? Location);

public sealed record TodayAttendance(AttendanceStatus Status, DateTimeOffset? CheckIn, DateTimeOffset? CheckOut);

public sealed record LeaveBalanceSummary(Guid LeaveTypeId, string LeaveType, decimal Balance, decimal Used);

public sealed record OpenTaskSummary(Guid Id, string Title, Guid ProjectId, WorkItemStatus Status, DateOnly? DueDate);

public sealed record LatestPayslipSummary(
    Guid PayslipId, DateOnly PeriodStart, DateOnly PeriodEnd, PayslipStatus Status, decimal? Net);

public sealed record EmployeeDashboard(
    Guid EmployeeId, DateOnly AsOf, TodayAttendance? Attendance, IReadOnlyList<LeaveBalanceSummary> LeaveBalances,
    int OpenTaskCount, IReadOnlyList<OpenTaskSummary> OpenTasks, int DraftTimesheets, int SubmittedTimesheets,
    LatestPayslipSummary? LatestPayslip, int UnreadNotifications, IReadOnlyList<UpcomingHoliday>? UpcomingHolidays = null);

public sealed record TeamAttendanceToday(int Present, int Remote, int HalfDay, int Absent, int NotRecorded);

public sealed record ProjectProgress(
    Guid ProjectId, string Code, string Name, ProjectStatus Status, int TotalTasks, int DoneTasks, decimal PercentComplete);

public sealed record ManagerDashboard(
    Guid ManagerId, DateOnly AsOf, int TeamMembers, TeamAttendanceToday AttendanceToday, PendingApprovals PendingApprovals,
    IReadOnlyList<ProjectProgress> Projects, int TotalTasks, int CompletedTasks, decimal TaskCompletionPercent);

public sealed record PayrollRunSummary(
    Guid Id, DateOnly PeriodStart, DateOnly PeriodEnd, PayrollRunStatus Status, decimal TotalGross, decimal TotalNet,
    int PayslipCount, int PaidPayslips);

public sealed record CurrencyAmount(string Currency, int Count, decimal Total);

public sealed record FinanceDashboard(
    DateOnly AsOf, PayrollRunSummary? LatestRun, int PendingPayrollApprovals,
    int ExpensesAwaitingApproval, IReadOnlyList<CurrencyAmount> ExpenseReimbursementsPending);
