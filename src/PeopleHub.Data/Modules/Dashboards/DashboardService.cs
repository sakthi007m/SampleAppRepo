using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Dashboards;

public interface IDashboardService
{
    Task<HrDashboard> GetHrAsync(CancellationToken ct = default);

    /// <summary>Net pay of the latest payslip is included only when <paramref name="includePayslipNet"/> is true (the owner).</summary>
    Task<EmployeeDashboard> GetEmployeeAsync(Guid employeeId, bool includePayslipNet, CancellationToken ct = default);

    Task<ManagerDashboard> GetManagerAsync(Guid managerId, CancellationToken ct = default);
    Task<FinanceDashboard> GetFinanceAsync(CancellationToken ct = default);
}

/// <summary>Read-only aggregations over the live tables; every query is a projection or count with no tracking.</summary>
public sealed class DashboardService : IDashboardService
{
    private const int TrendDays = 14;
    private const int NewJoinerDays = 30;
    private const int OpenTaskPreview = 10;

    private readonly PeopleHubDbContext _db;
    private readonly TimeProvider _time;

    public DashboardService(PeopleHubDbContext db, TimeProvider? timeProvider = null)
    {
        _db = db;
        _time = timeProvider ?? TimeProvider.System;
    }

    private const int HolidayLookaheadDays = 90;
    private const int UpcomingHolidayCount = 5;

    private DateOnly Today => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

    public async Task<HrDashboard> GetHrAsync(CancellationToken ct = default)
    {
        DateOnly today = Today;
        DateOnly joinersFrom = today.AddDays(-NewJoinerDays);
        DateOnly trendFrom = today.AddDays(-(TrendDays - 1));

        var statusCounts = await _db.Employees.AsNoTracking()
            .GroupBy(e => e.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);

        int newJoiners = await _db.Employees.AsNoTracking()
            .CountAsync(e => e.HireDate >= joinersFrom && e.HireDate <= today && e.Status != EmployeeStatus.Terminated, ct);

        int onLeaveToday = await _db.LeaveRequests.AsNoTracking()
            .Where(r => r.Status == LeaveRequestStatus.Approved && r.StartDate <= today && r.EndDate >= today)
            .Select(r => r.EmployeeId).Distinct().CountAsync(ct);

        PendingApprovals pending = await CountPendingAsync(null, ct);

        int pendingOnboarding = await _db.OnboardingTasks.AsNoTracking()
            .CountAsync(t => t.Status == OnboardingTaskStatus.Pending, ct);
        int overdueOnboarding = await _db.OnboardingTasks.AsNoTracking()
            .CountAsync(t => t.Status == OnboardingTaskStatus.Pending && t.DueDate != null && t.DueDate < today, ct);

        List<DepartmentHeadcount> departments = await (
            from e in _db.Employees.AsNoTracking()
            where e.Status != EmployeeStatus.Terminated
            join d in _db.Departments.AsNoTracking() on e.DepartmentId equals d.Id
            group e by new { d.Id, d.Name } into g
            orderby g.Key.Name
            select new DepartmentHeadcount(g.Key.Id, g.Key.Name, g.Count())).ToListAsync(ct);

        var attendanceRows = await _db.Attendance.AsNoTracking()
            .Where(a => a.Date >= trendFrom && a.Date <= today)
            .GroupBy(a => new { a.Date, a.Status })
            .Select(g => new { g.Key.Date, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);
        var trend = new List<AttendanceTrendPoint>(TrendDays);
        for (int offset = 0; offset < TrendDays; offset++)
        {
            DateOnly day = trendFrom.AddDays(offset);
            int Count(AttendanceStatus s) => attendanceRows.Where(r => r.Date == day && r.Status == s).Sum(r => r.Count);
            trend.Add(new AttendanceTrendPoint(day, Count(AttendanceStatus.Present), Count(AttendanceStatus.Remote),
                Count(AttendanceStatus.HalfDay), Count(AttendanceStatus.Absent)));
        }

        return new HrDashboard(
            today,
            statusCounts.Sum(s => s.Count),
            statusCounts.Where(s => s.Status == EmployeeStatus.Active).Sum(s => s.Count),
            newJoiners, onLeaveToday, pending, departments, trend, pendingOnboarding, overdueOnboarding);
    }

    public async Task<EmployeeDashboard> GetEmployeeAsync(Guid employeeId, bool includePayslipNet, CancellationToken ct = default)
    {
        if (!await _db.Employees.AsNoTracking().AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
        DateOnly today = Today;

        TodayAttendance? attendance = await _db.Attendance.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.Date == today)
            .Select(a => new TodayAttendance(a.Status, a.CheckIn, a.CheckOut))
            .FirstOrDefaultAsync(ct);

        List<LeaveBalanceSummary> balances = await (
            from b in _db.LeaveBalances.AsNoTracking()
            where b.EmployeeId == employeeId && b.Year == today.Year
            join t in _db.LeaveTypes.AsNoTracking() on b.LeaveTypeId equals t.Id
            orderby t.Name
            select new LeaveBalanceSummary(t.Id, t.Name, b.Balance, b.Used)).ToListAsync(ct);

        IQueryable<ProjectTask> openTasks = _db.Tasks.AsNoTracking()
            .Where(t => t.AssigneeId == employeeId && t.Status != WorkItemStatus.Done && t.Status != WorkItemStatus.Cancelled);
        int openTaskCount = await openTasks.CountAsync(ct);
        List<OpenTaskSummary> taskPreview = await openTasks
            .OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.Title)
            .Take(OpenTaskPreview)
            .Select(t => new OpenTaskSummary(t.Id, t.Title, t.ProjectId, t.Status, t.DueDate))
            .ToListAsync(ct);

        var sheetCounts = await _db.Timesheets.AsNoTracking()
            .Where(t => t.EmployeeId == employeeId && (t.Status == TimesheetStatus.Draft || t.Status == TimesheetStatus.Submitted))
            .GroupBy(t => t.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);

        var payslip = await (
            from p in _db.Payslips.AsNoTracking()
            where p.EmployeeId == employeeId && p.Status != PayslipStatus.Draft
            join r in _db.PayrollRuns.AsNoTracking() on p.PayrollRunId equals r.Id
            orderby r.PeriodEnd descending, p.CreatedAt descending
            select new { p.Id, r.PeriodStart, r.PeriodEnd, p.Status, p.Net }).FirstOrDefaultAsync(ct);

        DateOnly holidayHorizon = today.AddDays(HolidayLookaheadDays);
        List<UpcomingHoliday> holidays = await _db.Holidays.AsNoTracking()
            .Where(h => h.Date >= today && h.Date <= holidayHorizon)
            .OrderBy(h => h.Date).Take(UpcomingHolidayCount)
            .Select(h => new UpcomingHoliday(h.Date, h.Name, h.Location))
            .ToListAsync(ct);

        int unread = await _db.Notifications.AsNoTracking().CountAsync(n => n.RecipientId == employeeId && !n.IsRead, ct);

        return new EmployeeDashboard(
            employeeId, today, attendance, balances, openTaskCount, taskPreview,
            sheetCounts.Where(s => s.Status == TimesheetStatus.Draft).Sum(s => s.Count),
            sheetCounts.Where(s => s.Status == TimesheetStatus.Submitted).Sum(s => s.Count),
            payslip is null ? null : new LatestPayslipSummary(
                payslip.Id, payslip.PeriodStart, payslip.PeriodEnd, payslip.Status, includePayslipNet ? payslip.Net : null),
            unread, holidays);
    }

    public async Task<ManagerDashboard> GetManagerAsync(Guid managerId, CancellationToken ct = default)
    {
        if (!await _db.Employees.AsNoTracking().AnyAsync(e => e.Id == managerId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), managerId);
        }
        DateOnly today = Today;

        IQueryable<Guid> teamIds = _db.Employees.AsNoTracking()
            .Where(e => e.ManagerId == managerId && e.Status != EmployeeStatus.Terminated)
            .Select(e => e.Id);
        int teamSize = await teamIds.CountAsync(ct);

        var attendanceCounts = await _db.Attendance.AsNoTracking()
            .Where(a => a.Date == today && teamIds.Contains(a.EmployeeId))
            .GroupBy(a => a.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        int Of(AttendanceStatus s) => attendanceCounts.Where(a => a.Status == s).Sum(a => a.Count);
        int recorded = attendanceCounts.Sum(a => a.Count);
        var attendance = new TeamAttendanceToday(
            Of(AttendanceStatus.Present), Of(AttendanceStatus.Remote), Of(AttendanceStatus.HalfDay), Of(AttendanceStatus.Absent),
            Math.Max(0, teamSize - recorded));

        PendingApprovals pending = await CountPendingAsync(managerId, ct);

        var projects = await _db.Projects.AsNoTracking()
            .Where(p => p.ManagerId == managerId
                        && (p.Status == ProjectStatus.Planned || p.Status == ProjectStatus.Active || p.Status == ProjectStatus.OnHold))
            .OrderBy(p => p.Code)
            .Select(p => new { p.Id, p.Code, p.Name, p.Status })
            .ToListAsync(ct);
        var taskCounts = await (
            from t in _db.Tasks.AsNoTracking()
            join p in _db.Projects.AsNoTracking() on t.ProjectId equals p.Id
            where p.ManagerId == managerId && t.Status != WorkItemStatus.Cancelled
                  && (p.Status == ProjectStatus.Planned || p.Status == ProjectStatus.Active || p.Status == ProjectStatus.OnHold)
            group t by t.ProjectId into g
            select new { ProjectId = g.Key, Total = g.Count(), Done = g.Count(t => t.Status == WorkItemStatus.Done) })
            .ToListAsync(ct);

        var progress = projects.Select(p =>
        {
            var c = taskCounts.FirstOrDefault(t => t.ProjectId == p.Id);
            int total = c?.Total ?? 0;
            int done = c?.Done ?? 0;
            return new ProjectProgress(p.Id, p.Code, p.Name, p.Status, total, done, Percent(done, total));
        }).ToList();
        int allTasks = progress.Sum(p => p.TotalTasks);
        int doneTasks = progress.Sum(p => p.DoneTasks);

        return new ManagerDashboard(managerId, today, teamSize, attendance, pending, progress, allTasks, doneTasks, Percent(doneTasks, allTasks));
    }

    public async Task<FinanceDashboard> GetFinanceAsync(CancellationToken ct = default)
    {
        PayrollRunSummary? latest = null;
        var run = await _db.PayrollRuns.AsNoTracking()
            .Where(r => r.Status != PayrollRunStatus.Cancelled)
            .OrderByDescending(r => r.PeriodStart).ThenByDescending(r => r.CreatedAt)
            .Select(r => new { r.Id, r.PeriodStart, r.PeriodEnd, r.Status, r.TotalGross, r.TotalNet })
            .FirstOrDefaultAsync(ct);
        if (run is not null)
        {
            var slipCounts = await _db.Payslips.AsNoTracking()
                .Where(p => p.PayrollRunId == run.Id)
                .GroupBy(p => p.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
            latest = new PayrollRunSummary(run.Id, run.PeriodStart, run.PeriodEnd, run.Status, run.TotalGross, run.TotalNet,
                slipCounts.Sum(s => s.Count), slipCounts.Where(s => s.Status == PayslipStatus.Paid).Sum(s => s.Count));
        }

        int pendingRuns = await _db.PayrollRuns.AsNoTracking()
            .CountAsync(r => r.Status == PayrollRunStatus.Draft || r.Status == PayrollRunStatus.Processing, ct);
        int awaitingApproval = await _db.Expenses.AsNoTracking().CountAsync(e => e.Status == ExpenseStatus.Submitted, ct);
        var reimbursements = await _db.Expenses.AsNoTracking()
            .Where(e => e.Status == ExpenseStatus.Approved)
            .GroupBy(e => e.Currency)
            .Select(g => new { Currency = g.Key, Count = g.Count(), Total = g.Sum(e => e.Amount) })
            .ToListAsync(ct);

        return new FinanceDashboard(
            Today, latest, pendingRuns, awaitingApproval,
            reimbursements.OrderBy(r => r.Currency).Select(r => new CurrencyAmount(r.Currency.Trim(), r.Count, r.Total)).ToList());
    }

    /// <summary>Counts Pending leave, Submitted timesheets and Submitted expenses, optionally limited to a manager's reports.</summary>
    private async Task<PendingApprovals> CountPendingAsync(Guid? managerId, CancellationToken ct)
    {
        IQueryable<LeaveRequest> leave = _db.LeaveRequests.AsNoTracking().Where(r => r.Status == LeaveRequestStatus.Pending);
        IQueryable<Timesheet> sheets = _db.Timesheets.AsNoTracking().Where(t => t.Status == TimesheetStatus.Submitted);
        IQueryable<Expense> expenses = _db.Expenses.AsNoTracking().Where(e => e.Status == ExpenseStatus.Submitted);

        if (managerId is Guid manager)
        {
            IQueryable<Guid> team = _db.Employees.AsNoTracking()
                .Where(e => e.ManagerId == manager && e.Status != EmployeeStatus.Terminated).Select(e => e.Id);
            leave = leave.Where(r => team.Contains(r.EmployeeId));
            sheets = sheets.Where(t => team.Contains(t.EmployeeId));
            expenses = expenses.Where(e => team.Contains(e.EmployeeId));
        }

        // Sequential on purpose: one DbContext cannot run concurrent queries.
        return new PendingApprovals(await leave.CountAsync(ct), await sheets.CountAsync(ct), await expenses.CountAsync(ct));
    }

    private static decimal Percent(int done, int total) =>
        total == 0 ? 0m : Math.Round(done * 100m / total, 1, MidpointRounding.AwayFromZero);
}
