using FluentAssertions;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Dashboards;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModDashboardsTests : DatabaseTestBase
{
    private readonly TestData _data;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public ModDashboardsTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    private async Task SeedAsync(Action<PeopleHub.Data.PeopleHubDbContext> add)
    {
        await using var db = NewContext();
        add(db);
        await db.SaveChangesAsync();
    }

    private async Task<T> RunAsync<T>(Func<IDashboardService, Task<T>> call)
    {
        await using var db = NewContext();
        return await call(new DashboardService(db));
    }

    private static Employee NewEmployee(Guid deptId, Guid designationId, string tag, DateOnly hireDate,
        EmployeeStatus status = EmployeeStatus.Active, Guid? managerId = null) => new()
    {
        Code = "D" + tag, FirstName = "F" + tag, LastName = "L" + tag, Email = $"{tag}@example.test",
        HireDate = hireDate, Status = status, DepartmentId = deptId, DesignationId = designationId, ManagerId = managerId,
    };

    [Fact]
    public async Task Hr_CountsMatchSeededData()
    {
        Department eng = await _data.AddDepartmentAsync("Engineering");
        Department ops = await _data.AddDepartmentAsync("Operations");
        Designation designation = await _data.AddDesignationAsync();
        LeaveType leaveType = await _data.AddLeaveTypeAsync();
        DateOnly today = Today;

        var veteran = NewEmployee(eng.Id, designation.Id, "vet", new DateOnly(2018, 1, 1));
        var joiner = NewEmployee(eng.Id, designation.Id, "new", today.AddDays(-5));
        var oldJoiner = NewEmployee(ops.Id, designation.Id, "old", today.AddDays(-40));
        var gone = NewEmployee(ops.Id, designation.Id, "gone", today.AddDays(-3), EmployeeStatus.Terminated);
        await SeedAsync(db => db.Employees.AddRange(veteran, joiner, oldJoiner, gone));

        await SeedAsync(db =>
        {
            db.LeaveRequests.Add(new LeaveRequest { EmployeeId = veteran.Id, LeaveTypeId = leaveType.Id, StartDate = today.AddDays(-1), EndDate = today.AddDays(1), Days = 3, Status = LeaveRequestStatus.Approved });
            db.LeaveRequests.Add(new LeaveRequest { EmployeeId = veteran.Id, LeaveTypeId = leaveType.Id, StartDate = today.AddDays(-10), EndDate = today.AddDays(-9), Days = 2, Status = LeaveRequestStatus.Approved });
            db.LeaveRequests.Add(new LeaveRequest { EmployeeId = joiner.Id, LeaveTypeId = leaveType.Id, StartDate = today.AddDays(5), EndDate = today.AddDays(5), Days = 1, Status = LeaveRequestStatus.Pending });
            db.Timesheets.Add(new Timesheet { EmployeeId = joiner.Id, WeekStartDate = MondayOf(today), Status = TimesheetStatus.Submitted });
            db.Expenses.Add(new Expense { EmployeeId = joiner.Id, Category = "Travel", Amount = 50, ExpenseDate = today, Status = ExpenseStatus.Submitted });
            db.Attendance.Add(new AttendanceRecord { EmployeeId = veteran.Id, Date = today, Status = AttendanceStatus.Present });
            db.Attendance.Add(new AttendanceRecord { EmployeeId = joiner.Id, Date = today, Status = AttendanceStatus.Remote });
            db.Attendance.Add(new AttendanceRecord { EmployeeId = oldJoiner.Id, Date = today, Status = AttendanceStatus.Absent });
            db.Attendance.Add(new AttendanceRecord { EmployeeId = veteran.Id, Date = today.AddDays(-1), Status = AttendanceStatus.Present });
            db.Attendance.Add(new AttendanceRecord { EmployeeId = veteran.Id, Date = today.AddDays(-20), Status = AttendanceStatus.Present });
        });

        HrDashboard hr = await RunAsync(s => s.GetHrAsync());

        hr.TotalEmployees.Should().Be(4);
        hr.ActiveEmployees.Should().Be(3);
        hr.NewJoinersLast30Days.Should().Be(1, "terminated and older hires are excluded");
        hr.EmployeesOnLeaveToday.Should().Be(1);
        hr.PendingApprovals.Should().Be(new PendingApprovals(1, 1, 1));
        hr.DepartmentDistribution.Should().BeEquivalentTo(new[]
        {
            new DepartmentHeadcount(eng.Id, "Engineering", 2),
            new DepartmentHeadcount(ops.Id, "Operations", 1),
        });
        hr.AttendanceTrend.Should().HaveCount(14);
        hr.AttendanceTrend[^1].Should().Be(new AttendanceTrendPoint(today, 1, 1, 0, 1));
        hr.AttendanceTrend[^2].Present.Should().Be(1);
        hr.AttendanceTrend.Sum(p => p.Present).Should().Be(2, "the record 20 days ago is outside the window");
    }

    [Fact]
    public async Task Employee_ReturnsOwnData_AndHidesNetUnlessOwner()
    {
        Department dept = await _data.AddDepartmentAsync();
        Designation designation = await _data.AddDesignationAsync();
        LeaveType leaveType = await _data.AddLeaveTypeAsync();
        Employee me = await _data.AddEmployeeAsync(dept.Id, designation.Id);
        Employee other = await _data.AddEmployeeAsync(dept.Id, designation.Id);
        DateOnly today = Today;
        var project = new Project { Code = "P-" + Guid.NewGuid().ToString("N")[..8], Name = "Proj", StartDate = today, ManagerId = other.Id, Status = ProjectStatus.Active };
        var run = new PayrollRun { PeriodStart = new DateOnly(2025, 1, 1), PeriodEnd = new DateOnly(2025, 1, 31), Status = PayrollRunStatus.Completed };
        var newerRun = new PayrollRun { PeriodStart = new DateOnly(2025, 2, 1), PeriodEnd = new DateOnly(2025, 2, 28), Status = PayrollRunStatus.Completed };
        await SeedAsync(db => { db.Projects.Add(project); db.PayrollRuns.AddRange(run, newerRun); });

        await SeedAsync(db =>
        {
            db.Attendance.Add(new AttendanceRecord { EmployeeId = me.Id, Date = today, Status = AttendanceStatus.Remote, CheckIn = DateTimeOffset.UtcNow });
            db.LeaveBalances.Add(new LeaveBalance { EmployeeId = me.Id, LeaveTypeId = leaveType.Id, Year = today.Year, Balance = 12, Used = 3 });
            db.Tasks.Add(new ProjectTask { ProjectId = project.Id, Title = "Open", AssigneeId = me.Id, Status = WorkItemStatus.InProgress });
            db.Tasks.Add(new ProjectTask { ProjectId = project.Id, Title = "Blocked", AssigneeId = me.Id, Status = WorkItemStatus.Blocked });
            db.Tasks.Add(new ProjectTask { ProjectId = project.Id, Title = "Done", AssigneeId = me.Id, Status = WorkItemStatus.Done });
            db.Tasks.Add(new ProjectTask { ProjectId = project.Id, Title = "Theirs", AssigneeId = other.Id, Status = WorkItemStatus.Todo });
            db.Timesheets.Add(new Timesheet { EmployeeId = me.Id, WeekStartDate = MondayOf(today), Status = TimesheetStatus.Draft });
            db.Timesheets.Add(new Timesheet { EmployeeId = me.Id, WeekStartDate = MondayOf(today).AddDays(-7), Status = TimesheetStatus.Submitted });
            db.Timesheets.Add(new Timesheet { EmployeeId = me.Id, WeekStartDate = MondayOf(today).AddDays(-14), Status = TimesheetStatus.Approved });
            db.Payslips.Add(new Payslip { PayrollRunId = run.Id, EmployeeId = me.Id, Gross = 100, Net = 70, Status = PayslipStatus.Issued });
            db.Payslips.Add(new Payslip { PayrollRunId = newerRun.Id, EmployeeId = me.Id, Gross = 200, Net = 150, Status = PayslipStatus.Paid });
            db.Payslips.Add(new Payslip { PayrollRunId = newerRun.Id, EmployeeId = other.Id, Gross = 999, Net = 999, Status = PayslipStatus.Paid });
            db.Notifications.Add(new Notification { RecipientId = me.Id, Type = "t", Title = "unread" });
            db.Notifications.Add(new Notification { RecipientId = me.Id, Type = "t", Title = "read", IsRead = true });
            db.Notifications.Add(new Notification { RecipientId = other.Id, Type = "t", Title = "theirs" });
        });

        EmployeeDashboard own = await RunAsync(s => s.GetEmployeeAsync(me.Id, includePayslipNet: true));

        own.Attendance!.Status.Should().Be(AttendanceStatus.Remote);
        own.LeaveBalances.Should().ContainSingle().Which.Should().Match<LeaveBalanceSummary>(b => b.Balance == 12 && b.Used == 3);
        own.OpenTaskCount.Should().Be(2);
        own.OpenTasks.Select(t => t.Title).Should().BeEquivalentTo("Open", "Blocked");
        own.DraftTimesheets.Should().Be(1);
        own.SubmittedTimesheets.Should().Be(1);
        own.LatestPayslip!.Net.Should().Be(150m);
        own.LatestPayslip.PeriodEnd.Should().Be(new DateOnly(2025, 2, 28));
        own.UnreadNotifications.Should().Be(1);

        EmployeeDashboard viewedByOther = await RunAsync(s => s.GetEmployeeAsync(me.Id, includePayslipNet: false));
        viewedByOther.LatestPayslip!.Net.Should().BeNull();

        await ((Func<Task>)(() => RunAsync(s => s.GetEmployeeAsync(Guid.NewGuid(), true)))).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Manager_AggregatesOnlyTheirTeamAndProjects()
    {
        Department dept = await _data.AddDepartmentAsync();
        Designation designation = await _data.AddDesignationAsync();
        Employee manager = await _data.AddEmployeeAsync(dept.Id, designation.Id);
        Employee outsider = await _data.AddEmployeeAsync(dept.Id, designation.Id);
        DateOnly today = Today;
        var a = NewEmployee(dept.Id, designation.Id, "ta", today.AddDays(-100), managerId: manager.Id);
        var b = NewEmployee(dept.Id, designation.Id, "tb", today.AddDays(-100), managerId: manager.Id);
        var c = NewEmployee(dept.Id, designation.Id, "tc", today.AddDays(-100), managerId: manager.Id);
        var left = NewEmployee(dept.Id, designation.Id, "td", today.AddDays(-100), EmployeeStatus.Terminated, manager.Id);
        await SeedAsync(db => db.Employees.AddRange(a, b, c, left));

        LeaveType leaveType = await _data.AddLeaveTypeAsync();
        var mine = new Project { Code = "M-" + Guid.NewGuid().ToString("N")[..8], Name = "Mine", StartDate = today, ManagerId = manager.Id, Status = ProjectStatus.Active };
        var done = new Project { Code = "C-" + Guid.NewGuid().ToString("N")[..8], Name = "Completed", StartDate = today, ManagerId = manager.Id, Status = ProjectStatus.Completed };
        var theirs = new Project { Code = "T-" + Guid.NewGuid().ToString("N")[..8], Name = "Theirs", StartDate = today, ManagerId = outsider.Id, Status = ProjectStatus.Active };
        await SeedAsync(db => db.Projects.AddRange(mine, done, theirs));

        await SeedAsync(db =>
        {
            db.Attendance.Add(new AttendanceRecord { EmployeeId = a.Id, Date = today, Status = AttendanceStatus.Present });
            db.Attendance.Add(new AttendanceRecord { EmployeeId = b.Id, Date = today, Status = AttendanceStatus.Remote });
            db.Attendance.Add(new AttendanceRecord { EmployeeId = outsider.Id, Date = today, Status = AttendanceStatus.Present });
            db.LeaveRequests.Add(new LeaveRequest { EmployeeId = a.Id, LeaveTypeId = leaveType.Id, StartDate = today.AddDays(3), EndDate = today.AddDays(3), Days = 1 });
            db.LeaveRequests.Add(new LeaveRequest { EmployeeId = outsider.Id, LeaveTypeId = leaveType.Id, StartDate = today.AddDays(3), EndDate = today.AddDays(3), Days = 1 });
            db.Timesheets.Add(new Timesheet { EmployeeId = b.Id, WeekStartDate = MondayOf(today), Status = TimesheetStatus.Submitted });
            db.Timesheets.Add(new Timesheet { EmployeeId = c.Id, WeekStartDate = MondayOf(today), Status = TimesheetStatus.Submitted });
            db.Expenses.Add(new Expense { EmployeeId = c.Id, Category = "Meals", Amount = 20, ExpenseDate = today, Status = ExpenseStatus.Submitted });
            db.Expenses.Add(new Expense { EmployeeId = c.Id, Category = "Meals", Amount = 20, ExpenseDate = today, Status = ExpenseStatus.Approved });
            db.Tasks.Add(new ProjectTask { ProjectId = mine.Id, Title = "t1", Status = WorkItemStatus.Done });
            db.Tasks.Add(new ProjectTask { ProjectId = mine.Id, Title = "t2", Status = WorkItemStatus.Done });
            db.Tasks.Add(new ProjectTask { ProjectId = mine.Id, Title = "t3", Status = WorkItemStatus.Todo });
            db.Tasks.Add(new ProjectTask { ProjectId = mine.Id, Title = "t4", Status = WorkItemStatus.InProgress });
            db.Tasks.Add(new ProjectTask { ProjectId = done.Id, Title = "ignored", Status = WorkItemStatus.Done });
            db.Tasks.Add(new ProjectTask { ProjectId = theirs.Id, Title = "other", Status = WorkItemStatus.Done });
        });

        ManagerDashboard dash = await RunAsync(s => s.GetManagerAsync(manager.Id));

        dash.TeamMembers.Should().Be(3);
        dash.AttendanceToday.Should().Be(new TeamAttendanceToday(1, 1, 0, 0, 1));
        dash.PendingApprovals.Should().Be(new PendingApprovals(1, 2, 1));
        dash.Projects.Should().ContainSingle().Which.Should().Match<ProjectProgress>(p =>
            p.ProjectId == mine.Id && p.TotalTasks == 4 && p.DoneTasks == 2 && p.PercentComplete == 50m);
        dash.TotalTasks.Should().Be(4);
        dash.CompletedTasks.Should().Be(2);
        dash.TaskCompletionPercent.Should().Be(50m);

        ManagerDashboard empty = await RunAsync(s => s.GetManagerAsync(outsider.Id));
        empty.TeamMembers.Should().Be(0);
        empty.Projects.Should().ContainSingle();
    }

    [Fact]
    public async Task Finance_SummarizesLatestRunAndPendingMoney()
    {
        Employee e1 = await _data.AddEmployeeAsync();
        Employee e2 = await _data.AddEmployeeAsync();
        var older = new PayrollRun { PeriodStart = new DateOnly(2025, 1, 1), PeriodEnd = new DateOnly(2025, 1, 31), Status = PayrollRunStatus.Completed, TotalGross = 1, TotalNet = 1 };
        var latest = new PayrollRun { PeriodStart = new DateOnly(2025, 2, 1), PeriodEnd = new DateOnly(2025, 2, 28), Status = PayrollRunStatus.Completed, TotalGross = 300, TotalNet = 210 };
        var cancelled = new PayrollRun { PeriodStart = new DateOnly(2025, 3, 1), PeriodEnd = new DateOnly(2025, 3, 31), Status = PayrollRunStatus.Cancelled };
        var draft = new PayrollRun { PeriodStart = new DateOnly(2025, 4, 1), PeriodEnd = new DateOnly(2025, 4, 30), Status = PayrollRunStatus.Draft };
        await SeedAsync(db => db.PayrollRuns.AddRange(older, latest, cancelled, draft));
        await SeedAsync(db =>
        {
            db.Payslips.Add(new Payslip { PayrollRunId = latest.Id, EmployeeId = e1.Id, Gross = 100, Net = 70, Status = PayslipStatus.Paid });
            db.Payslips.Add(new Payslip { PayrollRunId = latest.Id, EmployeeId = e2.Id, Gross = 200, Net = 140, Status = PayslipStatus.Issued });
            db.Expenses.Add(new Expense { EmployeeId = e1.Id, Category = "A", Amount = 10.5m, Currency = "USD", ExpenseDate = Today, Status = ExpenseStatus.Approved });
            db.Expenses.Add(new Expense { EmployeeId = e1.Id, Category = "B", Amount = 4.5m, Currency = "USD", ExpenseDate = Today, Status = ExpenseStatus.Approved });
            db.Expenses.Add(new Expense { EmployeeId = e2.Id, Category = "C", Amount = 99m, Currency = "EUR", ExpenseDate = Today, Status = ExpenseStatus.Approved });
            db.Expenses.Add(new Expense { EmployeeId = e2.Id, Category = "D", Amount = 7m, Currency = "USD", ExpenseDate = Today, Status = ExpenseStatus.Submitted });
            db.Expenses.Add(new Expense { EmployeeId = e2.Id, Category = "E", Amount = 7m, Currency = "USD", ExpenseDate = Today, Status = ExpenseStatus.Reimbursed });
        });

        FinanceDashboard finance = await RunAsync(s => s.GetFinanceAsync());

        finance.LatestRun!.Id.Should().Be(draft.Id);
        finance.LatestRun.PeriodStart.Should().Be(new DateOnly(2025, 4, 1), "the newest non-cancelled period is the draft run");
        finance.PendingPayrollApprovals.Should().Be(1);
        finance.ExpensesAwaitingApproval.Should().Be(1);
        finance.ExpenseReimbursementsPending.Should().BeEquivalentTo(new[]
        {
            new CurrencyAmount("EUR", 1, 99m),
            new CurrencyAmount("USD", 2, 15m),
        });
    }

    [Fact]
    public async Task Finance_LatestCompletedRunIncludesPayslipTotals()
    {
        Employee e1 = await _data.AddEmployeeAsync();
        Employee e2 = await _data.AddEmployeeAsync();
        var latest = new PayrollRun { PeriodStart = new DateOnly(2025, 2, 1), PeriodEnd = new DateOnly(2025, 2, 28), Status = PayrollRunStatus.Completed, TotalGross = 300, TotalNet = 210 };
        await SeedAsync(db => db.PayrollRuns.Add(latest));
        await SeedAsync(db =>
        {
            db.Payslips.Add(new Payslip { PayrollRunId = latest.Id, EmployeeId = e1.Id, Gross = 100, Net = 70, Status = PayslipStatus.Paid });
            db.Payslips.Add(new Payslip { PayrollRunId = latest.Id, EmployeeId = e2.Id, Gross = 200, Net = 140, Status = PayslipStatus.Issued });
        });

        FinanceDashboard finance = await RunAsync(s => s.GetFinanceAsync());

        finance.LatestRun.Should().NotBeNull();
        finance.LatestRun!.TotalNet.Should().Be(210m);
        finance.LatestRun.PayslipCount.Should().Be(2);
        finance.LatestRun.PaidPayslips.Should().Be(1);
        finance.PendingPayrollApprovals.Should().Be(0);
    }

    [Fact]
    public async Task Dashboards_OnEmptyDatabase_ReturnZeroesNotErrors()
    {
        HrDashboard hr = await RunAsync(s => s.GetHrAsync());
        hr.TotalEmployees.Should().Be(0);
        hr.AttendanceTrend.Should().HaveCount(14).And.OnlyContain(p => p.Present == 0);

        FinanceDashboard finance = await RunAsync(s => s.GetFinanceAsync());
        finance.LatestRun.Should().BeNull();
        finance.ExpenseReimbursementsPending.Should().BeEmpty();
    }

    [Fact]
    public async Task Employee_ShowsUpcomingHolidays_AndIgnoresCancelledTasks()
    {
        Employee me = await _data.AddEmployeeAsync();
        DateOnly today = Today;
        var project = new Project { Code = "P-" + Guid.NewGuid().ToString("N")[..8], Name = "Proj", StartDate = today, ManagerId = me.Id, Status = ProjectStatus.Active };
        await SeedAsync(db => db.Projects.Add(project));
        await SeedAsync(db =>
        {
            db.Holidays.Add(new Holiday { Date = today.AddDays(-2), Name = "Past" });
            db.Holidays.Add(new Holiday { Date = today.AddDays(20), Name = "Later", Location = "HQ" });
            db.Holidays.Add(new Holiday { Date = today.AddDays(5), Name = "Soon" });
            db.Holidays.Add(new Holiday { Date = today.AddDays(200), Name = "TooFar" });
            db.Tasks.Add(new ProjectTask { ProjectId = project.Id, Title = "Live", AssigneeId = me.Id, Status = WorkItemStatus.InReview });
            db.Tasks.Add(new ProjectTask { ProjectId = project.Id, Title = "Dropped", AssigneeId = me.Id, Status = WorkItemStatus.Cancelled });
        });

        EmployeeDashboard dashboard = await RunAsync(s => s.GetEmployeeAsync(me.Id, false));

        dashboard.UpcomingHolidays!.Select(h => h.Name).Should().Equal("Soon", "Later");
        dashboard.UpcomingHolidays![1].Location.Should().Be("HQ");
        dashboard.OpenTasks.Select(t => t.Title).Should().Equal("Live");

        ManagerDashboard manager = await RunAsync(s => s.GetManagerAsync(me.Id));
        manager.TotalTasks.Should().Be(1);
    }

    [Fact]
    public async Task Hr_CountsPendingAndOverdueOnboardingTasks()
    {
        Employee hire = await _data.AddEmployeeAsync();
        DateOnly today = Today;
        var checklist = new OnboardingChecklist { EmployeeId = hire.Id, Title = "New hire onboarding" };
        await SeedAsync(db => db.OnboardingChecklists.Add(checklist));
        await SeedAsync(db =>
        {
            db.OnboardingTasks.Add(new OnboardingTask { ChecklistId = checklist.Id, Title = "overdue", DueDate = today.AddDays(-1), Status = OnboardingTaskStatus.Pending });
            db.OnboardingTasks.Add(new OnboardingTask { ChecklistId = checklist.Id, Title = "due today", DueDate = today, Status = OnboardingTaskStatus.Pending });
            db.OnboardingTasks.Add(new OnboardingTask { ChecklistId = checklist.Id, Title = "no date", Status = OnboardingTaskStatus.Pending });
            db.OnboardingTasks.Add(new OnboardingTask { ChecklistId = checklist.Id, Title = "done", DueDate = today.AddDays(-5), Status = OnboardingTaskStatus.Completed });
            db.OnboardingTasks.Add(new OnboardingTask { ChecklistId = checklist.Id, Title = "skipped", DueDate = today.AddDays(-5), Status = OnboardingTaskStatus.Skipped });
        });

        HrDashboard hr = await RunAsync(s => s.GetHrAsync());

        hr.PendingOnboardingTasks.Should().Be(3);
        hr.OverdueOnboardingTasks.Should().Be(1);
    }

    private static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
