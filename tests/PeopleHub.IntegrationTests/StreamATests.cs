using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class StreamATests : DatabaseTestBase
{
    private static readonly DateOnly Week = new(2025, 3, 3); // a Monday
    private readonly TestData _data;

    public StreamATests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    // ---- allocator (pure) ----

    [Fact]
    public void Allocator_single_year_gets_all_days()
    {
        LeaveDayAllocator.Allocate(new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 7), 5m)
            .Should().Equal((2025, 5m));
    }

    [Fact]
    public void Allocator_splits_by_working_days_across_years()
    {
        // Wed 2025-12-31 (1 working day) .. Fri 2026-01-02 (2 working days)
        var shares = LeaveDayAllocator.Allocate(new DateOnly(2025, 12, 31), new DateOnly(2026, 1, 2), 3m);
        shares.Should().Equal((2025, 1m), (2026, 2m));
    }

    [Fact]
    public void Allocator_shares_always_sum_to_total()
    {
        var shares = LeaveDayAllocator.Allocate(new DateOnly(2024, 12, 20), new DateOnly(2026, 1, 10), 17m);
        shares.Sum(s => s.Days).Should().Be(17m);
        shares.Select(s => s.Year).Should().Equal(2024, 2025, 2026);
    }

    // ---- cross-year leave ----

    private async Task<(Employee Emp, Employee Approver, LeaveType Type)> LeaveSetupAsync(decimal bal2025, decimal bal2026)
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee approver = await _data.AddEmployeeAsync();
        LeaveType type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, 2025, bal2025);
        await _data.AddBalanceAsync(emp.Id, type.Id, 2026, bal2026);
        return (emp, approver, type);
    }

    private async Task<(decimal Balance, decimal Used)> BalanceAsync(Guid employeeId, Guid typeId, int year)
    {
        await using var db = NewContext();
        LeaveBalance b = await db.LeaveBalances.AsNoTracking()
            .SingleAsync(x => x.EmployeeId == employeeId && x.LeaveTypeId == typeId && x.Year == year);
        return (b.Balance, b.Used);
    }

    [Fact]
    public async Task Cross_year_request_approve_and_cancel_are_symmetric()
    {
        var (emp, approver, type) = await LeaveSetupAsync(10m, 10m);

        LeaveRequest request;
        await using (var db = NewContext())
        {
            request = await new LeaveService(db).RequestAsync(
                emp.Id, type.Id, new DateOnly(2025, 12, 31), new DateOnly(2026, 1, 2), "break");
        }
        request.Days.Should().Be(3m);
        request.Status.Should().Be(LeaveRequestStatus.Pending);

        await using (var db = NewContext())
        {
            await new LeaveService(db).ApproveAsync(request.Id, approver.Id);
        }
        (await BalanceAsync(emp.Id, type.Id, 2025)).Should().Be((9m, 1m));
        (await BalanceAsync(emp.Id, type.Id, 2026)).Should().Be((8m, 2m));

        await using (var db = NewContext())
        {
            await new LeaveService(db).CancelAsync(request.Id, approver.Id);
        }
        (await BalanceAsync(emp.Id, type.Id, 2025)).Should().Be((10m, 0m));
        (await BalanceAsync(emp.Id, type.Id, 2026)).Should().Be((10m, 0m));
    }

    [Fact]
    public async Task Cross_year_approve_fails_atomically_when_one_year_is_short()
    {
        Employee emp = await _data.AddEmployeeAsync();
        Employee approver = await _data.AddEmployeeAsync();
        LeaveType type = await _data.AddLeaveTypeAsync();
        await _data.AddBalanceAsync(emp.Id, type.Id, 2025, 10m);
        await _data.AddBalanceAsync(emp.Id, type.Id, 2026, 0m);

        LeaveRequest request;
        await using (var db = NewContext())
        {
            // Insert directly: RequestAsync would already refuse this.
            request = new LeaveRequest
            {
                EmployeeId = emp.Id, LeaveTypeId = type.Id, Days = 3m,
                StartDate = new DateOnly(2025, 12, 31), EndDate = new DateOnly(2026, 1, 2),
            };
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();
        }

        await using (var db = NewContext())
        {
            Func<Task> act = () => new LeaveService(db).ApproveAsync(request.Id, approver.Id);
            await act.Should().ThrowAsync<InsufficientLeaveBalanceException>();
        }
        (await BalanceAsync(emp.Id, type.Id, 2025)).Should().Be((10m, 0m));
    }

    [Fact]
    public async Task Request_errors_for_short_balance_bad_range_overlap_and_inactive_employee()
    {
        var (emp, _, type) = await LeaveSetupAsync(1m, 10m);
        await using var db = NewContext();
        var service = new LeaveService(db);

        // Mon-Wed 2025 needs 3 days, only 1 available.
        await service.Invoking(s => s.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 5), null))
            .Should().ThrowAsync<InsufficientLeaveBalanceException>();
        await service.Invoking(s => s.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 5), new DateOnly(2025, 3, 3), null))
            .Should().ThrowAsync<InvalidLeaveRequestException>();
        await service.Invoking(s => s.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 8), new DateOnly(2025, 3, 9), null))
            .Should().ThrowAsync<InvalidLeaveRequestException>();

        await service.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 3), null);
        await service.Invoking(s => s.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 3), null))
            .Should().ThrowAsync<InvalidLeaveRequestException>();

        Employee gone = await _data.AddEmployeeAsync(status: EmployeeStatus.Terminated);
        await service.Invoking(s => s.RequestAsync(gone.Id, type.Id, new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 3), null))
            .Should().ThrowAsync<EmployeeNotActiveException>();
    }

    [Fact]
    public async Task Leave_list_and_balance_queries_filter_and_page()
    {
        var (emp, approver, type) = await LeaveSetupAsync(20m, 20m);
        await using var db = NewContext();
        var service = new LeaveService(db);
        LeaveRequest first = await service.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 3, 3), new DateOnly(2025, 3, 3), null);
        await service.RequestAsync(emp.Id, type.Id, new DateOnly(2025, 4, 7), new DateOnly(2025, 4, 7), null);
        await service.RejectAsync(first.Id, approver.Id);

        (await service.ListRequestsAsync(emp.Id, null, 1, 10)).TotalCount.Should().Be(2);
        PagedResult<LeaveRequest> pending = await service.ListRequestsAsync(emp.Id, LeaveRequestStatus.Pending);
        pending.Items.Should().ContainSingle().Which.StartDate.Should().Be(new DateOnly(2025, 4, 7));
        PagedResult<LeaveRequest> page2 = await service.ListRequestsAsync(null, null, 2, 1);
        page2.Items.Should().HaveCount(1);
        page2.TotalCount.Should().Be(2);

        (await service.GetBalancesAsync(emp.Id)).Should().HaveCount(2);
        (await service.GetBalancesAsync(emp.Id, 2026)).Should().ContainSingle();
        (await service.ListLeaveTypesAsync()).Should().Contain(t => t.Id == type.Id);
        await service.Invoking(s => s.ListRequestsAsync(null, null, 0, 10)).Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // ---- case parity ----

    [Fact]
    public async Task Employee_email_and_code_are_normalized_and_unique_case_insensitively()
    {
        Employee first = await _data.AddEmployeeAsync(email: "Mixed.Case@Example.TEST", code: "ab-1");
        await using (var db = NewContext())
        {
            Employee stored = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == first.Id);
            stored.Email.Should().Be("mixed.case@example.test");
            stored.Code.Should().Be("AB-1");
        }

        Func<Task> dupEmail = () => _data.AddEmployeeAsync(email: "MIXED.CASE@example.test");
        (await dupEmail.Should().ThrowAsync<DbUpdateException>()).Which
            .Should().Match<Exception>(ex => DbErrorClassifier.IsUniqueViolation(ex));

        Func<Task> dupCode = () => _data.AddEmployeeAsync(code: "Ab-1");
        (await dupCode.Should().ThrowAsync<DbUpdateException>()).Which
            .Should().Match<Exception>(ex => DbErrorClassifier.IsUniqueViolation(ex));
    }

    // ---- assets ----

    [Fact]
    public async Task Asset_create_update_retire_and_listing()
    {
        await using var db = NewContext();
        var service = new AssetService(db);

        Asset asset = await service.CreateAsync(" lap-001 ", "Laptop", "IT", "SN1", new DateOnly(2024, 1, 1), 1200m);
        asset.Tag.Should().Be("LAP-001");
        asset.Status.Should().Be(AssetStatus.Available);

        await service.Invoking(s => s.CreateAsync("Lap-001", "Other", null, null, null, 1m))
            .Should().ThrowAsync<DuplicateAssetTagException>();
        await service.Invoking(s => s.CreateAsync("X", "Neg", null, null, null, -1m))
            .Should().ThrowAsync<InvalidAssetException>();

        Asset updated = await service.UpdateAsync(asset.Id, "Laptop Pro", "IT", "SN2", null, 1300m);
        updated.Name.Should().Be("Laptop Pro");
        updated.Tag.Should().Be("LAP-001");

        Employee emp = await _data.AddEmployeeAsync();
        await service.AssignAsync(asset.Id, emp.Id);
        await service.Invoking(s => s.RetireAsync(asset.Id)).Should().ThrowAsync<InvalidStateTransitionException>();
        (await service.ListAssignmentsAsync(null, emp.Id, true)).TotalCount.Should().Be(1);

        await service.ReturnAsync(asset.Id);
        (await service.ListAssignmentsAsync(asset.Id, null, true)).TotalCount.Should().Be(0);
        (await service.ListAssignmentsAsync(asset.Id, null, false)).TotalCount.Should().Be(1);

        Asset retired = await service.RetireAsync(asset.Id);
        retired.Status.Should().Be(AssetStatus.Retired);
        await service.Invoking(s => s.UpdateAsync(asset.Id, "n", null, null, null, 1m)).Should().ThrowAsync<InvalidStateTransitionException>();
        await service.Invoking(s => s.AssignAsync(asset.Id, emp.Id)).Should().ThrowAsync<AssetAlreadyAssignedException>();

        (await service.ListAsync(AssetStatus.Retired, "lap", 1, 10)).Items.Should().ContainSingle();
        (await service.ListAsync(AssetStatus.Available, null)).TotalCount.Should().Be(0);
        await service.Invoking(s => s.GetAsync(Guid.NewGuid())).Should().ThrowAsync<EntityNotFoundException>();
    }

    // ---- payroll reads ----

    [Fact]
    public async Task Payroll_list_methods_return_runs_and_payslips()
    {
        Employee emp = await _data.AddEmployeeAsync();
        await _data.AddSalaryAsync(emp.Id, 5000m);
        await using var db = NewContext();
        var service = new PayrollService(db);
        PayrollRun run = await service.RunPayrollAsync(2025, 3);
        await service.RunPayrollAsync(2025, 4);

        PagedResult<PayrollRun> runs = await service.ListRunsAsync(1, 10);
        runs.TotalCount.Should().Be(2);
        runs.Items[0].PeriodStart.Should().Be(new DateOnly(2025, 4, 1));
        (await service.GetRunAsync(run.Id)).Id.Should().Be(run.Id);
        (await service.ListPayslipsAsync(run.Id, null)).TotalCount.Should().Be(1);
        (await service.ListPayslipsAsync(null, emp.Id)).TotalCount.Should().Be(2);
        await service.Invoking(s => s.GetRunAsync(Guid.NewGuid())).Should().ThrowAsync<EntityNotFoundException>();
    }

    // ---- timesheets ----

    private sealed record Sheet(Employee Owner, Project Project, ProjectTask Task, Timesheet Timesheet);

    private async Task<Sheet> ArrangeSheetAsync()
    {
        Employee owner = await _data.AddEmployeeAsync();
        Employee manager = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var project = new Project { Code = "P" + Guid.NewGuid().ToString("N")[..8], Name = "P", StartDate = new DateOnly(2025, 1, 1), ManagerId = manager.Id };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        var task = new ProjectTask { ProjectId = project.Id, Title = "T" };
        db.Tasks.Add(task);
        db.ProjectAssignments.Add(new ProjectAssignment
        {
            ProjectId = project.Id, EmployeeId = owner.Id, AllocationPercent = 100, StartDate = new DateOnly(2025, 1, 1),
        });
        await db.SaveChangesAsync();
        Timesheet sheet = await new TimesheetService(db).GetOrCreateDraftAsync(owner.Id, Week);
        return new Sheet(owner, project, task, sheet);
    }

    private async Task SetStatusAsync(Guid employeeId, EmployeeStatus status)
    {
        await using var db = NewContext();
        Employee e = await db.Employees.SingleAsync(x => x.Id == employeeId);
        e.Status = status;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Entry_and_submit_require_an_active_owner()
    {
        Sheet s = await ArrangeSheetAsync();
        await using (var db = NewContext())
        {
            await new TimesheetService(db).AddOrUpdateEntryAsync(s.Timesheet.Id, s.Project.Id, null, Week, 4m, null);
        }

        await SetStatusAsync(s.Owner.Id, EmployeeStatus.Terminated);

        await using (var db = NewContext())
        {
            var service = new TimesheetService(db);
            await service.Invoking(x => x.AddOrUpdateEntryAsync(s.Timesheet.Id, s.Project.Id, null, Week.AddDays(1), 4m, null))
                .Should().ThrowAsync<EmployeeNotActiveException>();
            await service.Invoking(x => x.SubmitAsync(s.Timesheet.Id)).Should().ThrowAsync<EmployeeNotActiveException>();
        }
    }

    [Fact]
    public async Task First_submitted_at_is_kept_across_resubmits()
    {
        Sheet s = await ArrangeSheetAsync();
        Employee reviewer = await _data.AddEmployeeAsync();
        await using var db = NewContext();
        var service = new TimesheetService(db);
        await service.AddOrUpdateEntryAsync(s.Timesheet.Id, s.Project.Id, null, Week, 4m, null);

        Timesheet submitted = await service.SubmitAsync(s.Timesheet.Id);
        DateTimeOffset? first = submitted.FirstSubmittedAt;
        first.Should().NotBeNull();
        first.Should().BeCloseTo(submitted.SubmittedAt!.Value, TimeSpan.FromMilliseconds(1));

        await service.RejectAsync(s.Timesheet.Id, reviewer.Id, "fix it");
        await Task.Delay(20);
        Timesheet again = await service.SubmitAsync(s.Timesheet.Id);

        again.SubmittedAt.Should().BeAfter(first!.Value);
        again.FirstSubmittedAt.Should().BeCloseTo(first.Value, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Duplicate_entries_with_and_without_task_are_rejected_by_the_database()
    {
        Sheet s = await ArrangeSheetAsync();

        async Task InsertAsync(Guid? taskId)
        {
            await using var db = NewContext();
            db.TimesheetEntries.Add(new TimesheetEntry
            {
                TimesheetId = s.Timesheet.Id, ProjectId = s.Project.Id, TaskId = taskId, WorkDate = Week, Hours = 1m,
            });
            await db.SaveChangesAsync();
        }

        await InsertAsync(null);
        var nullDup = await ((Func<Task>)(() => InsertAsync(null))).Should().ThrowAsync<DbUpdateException>();
        AssertDbError(nullDup.Which, DbErrorKind.UniqueViolation);

        await InsertAsync(s.Task.Id);
        var taskDup = await ((Func<Task>)(() => InsertAsync(s.Task.Id))).Should().ThrowAsync<DbUpdateException>();
        AssertDbError(taskDup.Which, DbErrorKind.UniqueViolation);
    }
}
