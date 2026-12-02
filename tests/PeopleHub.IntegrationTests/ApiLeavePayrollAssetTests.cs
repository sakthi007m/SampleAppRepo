using System.Net;
using FluentAssertions;
using PeopleHub.Data.Entities;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ApiLeaveTests : ApiTestBase
{
    public ApiLeaveTests(DatabaseFixture fixture) : base(fixture) { }

    private sealed record Arrangement(Employee Employee, Employee Approver, LeaveType Type);

    private async Task<Arrangement> ArrangeAsync(decimal balance = 10)
    {
        Employee employee = await Data.AddEmployeeAsync();
        Employee approver = await Data.AddEmployeeAsync();
        LeaveType type = await Data.AddLeaveTypeAsync();
        await Data.AddBalanceAsync(employee.Id, type.Id, 2025, balance);
        return new Arrangement(employee, approver, type);
    }

    private Task<LeaveRequestDto> RequestAsync(Arrangement a, string start = "2025-05-05", string end = "2025-05-07") =>
        PostAsync<LeaveRequestDto>("/api/leave-requests",
            new { employeeId = a.Employee.Id, leaveTypeId = a.Type.Id, startDate = start, endDate = end, reason = "trip" },
            HttpStatusCode.Created);

    [Fact]
    public async Task Request_approve_then_cancel_restores_balance()
    {
        Arrangement a = await ArrangeAsync();
        LeaveRequestDto request = await RequestAsync(a);
        request.Status.Should().Be(LeaveRequestStatus.Pending);
        request.Days.Should().Be(3);

        LeaveRequestDto approved = await PostAsync<LeaveRequestDto>(
            $"/api/leave-requests/{request.Id}/approve", new { approverId = a.Approver.Id }, HttpStatusCode.OK);
        approved.Status.Should().Be(LeaveRequestStatus.Approved);
        approved.ReviewedById.Should().Be(a.Approver.Id);

        Page<LeaveBalanceDto> balances = await GetOkAsync<Page<LeaveBalanceDto>>($"/api/employees/{a.Employee.Id}/leave-balances?year=2025");
        balances.Items.Should().ContainSingle().Which.Should().Match<LeaveBalanceDto>(b => b.Balance == 7 && b.Used == 3);

        LeaveRequestDto cancelled = await PostAsync<LeaveRequestDto>(
            $"/api/leave-requests/{request.Id}/cancel", new { cancelledById = a.Employee.Id }, HttpStatusCode.OK);
        cancelled.Status.Should().Be(LeaveRequestStatus.Cancelled);
        cancelled.CancelledById.Should().Be(a.Employee.Id);

        balances = await GetOkAsync<Page<LeaveBalanceDto>>($"/api/employees/{a.Employee.Id}/leave-balances");
        balances.Items.Single().Balance.Should().Be(10);
    }

    [Fact]
    public async Task Reject_sets_status_and_cannot_be_approved_afterwards()
    {
        Arrangement a = await ArrangeAsync();
        LeaveRequestDto request = await RequestAsync(a);

        LeaveRequestDto rejected = await PostAsync<LeaveRequestDto>(
            $"/api/leave-requests/{request.Id}/reject", new { reviewerId = a.Approver.Id }, HttpStatusCode.OK);
        rejected.Status.Should().Be(LeaveRequestStatus.Rejected);

        HttpResponseMessage approve = await Client.PostAsync($"/api/leave-requests/{request.Id}/approve", Body(new { approverId = a.Approver.Id }));
        await AssertProblemAsync(approve, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Approve_without_enough_balance_returns_422()
    {
        Arrangement a = await ArrangeAsync(balance: 1);
        LeaveRequestDto request = await RequestAsync(a);
        HttpResponseMessage approve = await Client.PostAsync($"/api/leave-requests/{request.Id}/approve", Body(new { approverId = a.Approver.Id }));
        await AssertProblemAsync(approve, HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Overlapping_request_returns_409_and_bad_dates_400()
    {
        Arrangement a = await ArrangeAsync();
        await RequestAsync(a, "2025-05-05", "2025-05-07");

        HttpResponseMessage overlap = await Client.PostAsync("/api/leave-requests", Body(new
        {
            employeeId = a.Employee.Id, leaveTypeId = a.Type.Id, startDate = "2025-05-07", endDate = "2025-05-09",
        }));
        await AssertProblemAsync(overlap, HttpStatusCode.Conflict);

        HttpResponseMessage reversed = await Client.PostAsync("/api/leave-requests", Body(new
        {
            employeeId = a.Employee.Id, leaveTypeId = a.Type.Id, startDate = "2025-06-09", endDate = "2025-06-01",
        }));
        await AssertProblemAsync(reversed, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unknown_employee_or_request_returns_404()
    {
        LeaveType type = await Data.AddLeaveTypeAsync();
        HttpResponseMessage create = await Client.PostAsync("/api/leave-requests", Body(new
        {
            employeeId = Guid.NewGuid(), leaveTypeId = type.Id, startDate = "2025-05-05", endDate = "2025-05-06",
        }));
        await AssertProblemAsync(create, HttpStatusCode.NotFound);
        await AssertProblemAsync(await Client.GetAsync($"/api/leave-requests/{Guid.NewGuid()}"), HttpStatusCode.NotFound);
        await AssertProblemAsync(await Client.GetAsync($"/api/employees/{Guid.NewGuid()}/leave-balances"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_requests_filters_and_pages_and_leave_types_listed()
    {
        Arrangement a = await ArrangeAsync();
        await RequestAsync(a, "2025-05-05", "2025-05-06");
        await RequestAsync(a, "2025-06-02", "2025-06-03");

        Page<LeaveRequestDto> all = await GetOkAsync<Page<LeaveRequestDto>>($"/api/leave-requests?employeeId={a.Employee.Id}&page=1&pageSize=1");
        all.Total.Should().Be(2);
        all.Items.Should().HaveCount(1);
        (await GetOkAsync<Page<LeaveRequestDto>>("/api/leave-requests?status=Approved")).Total.Should().Be(0);
        (await GetOkAsync<Page<LeaveRequestDto>>("/api/leave-requests?from=2025-06-01&to=2025-06-30")).Total.Should().Be(1);

        (await GetOkAsync<Page<NamedDto>>("/api/leave-types")).Total.Should().Be(1);
    }
}

public sealed class ApiPayrollAndAssetTests : ApiTestBase
{
    public ApiPayrollAndAssetTests(DatabaseFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Payroll_flow_salary_run_duplicate_and_payslips()
    {
        Employee employee = await Data.AddEmployeeAsync();
        await PostAsync<System.Text.Json.JsonElement>($"/api/employees/{employee.Id}/salary-structures",
            new { effectiveFrom = "2025-01-01", baseSalary = 5000, allowances = 500, deductions = 100, taxRate = 0.2 }, HttpStatusCode.Created);

        PayrollRunDto run = await PostAsync<PayrollRunDto>("/api/payroll/runs", new { year = 2025, month = 3 }, HttpStatusCode.Created);
        run.Status.Should().Be(PayrollRunStatus.Completed);
        run.PayslipCount.Should().Be(1);
        run.TotalGross.Should().Be(5500m);
        run.TotalNet.Should().Be(4320m); // 5500 - 100 - (5400 * 0.2)

        await AssertProblemAsync(
            await Client.PostAsync("/api/payroll/runs", Body(new { year = 2025, month = 3 })), HttpStatusCode.Conflict);
        await AssertProblemAsync(
            await Client.PostAsync("/api/payroll/runs", Body(new { year = 2025, month = 13 })), HttpStatusCode.BadRequest);

        Page<PayrollRunDto> runs = await GetOkAsync<Page<PayrollRunDto>>("/api/payroll/runs?year=2025");
        runs.Total.Should().Be(1);
        runs.Items.Single().Id.Should().Be(run.Id);

        Page<PayslipDto> slips = await GetOkAsync<Page<PayslipDto>>($"/api/payroll/runs/{run.Id}/payslips");
        slips.Items.Should().ContainSingle().Which.Net.Should().Be(4320m);
        (await GetOkAsync<Page<PayslipDto>>($"/api/employees/{employee.Id}/payslips")).Total.Should().Be(1);
        await AssertProblemAsync(await Client.GetAsync($"/api/payroll/runs/{Guid.NewGuid()}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Salary_structure_validation_and_history_closes_previous()
    {
        Employee employee = await Data.AddEmployeeAsync();
        string url = $"/api/employees/{employee.Id}/salary-structures";
        await AssertProblemAsync(await Client.PostAsync(url, Body(
            new { effectiveFrom = "2025-01-01", baseSalary = 100, allowances = 0, deductions = 0, taxRate = 1.5 })), HttpStatusCode.BadRequest);

        await PostAsync<System.Text.Json.JsonElement>(url,
            new { effectiveFrom = "2025-01-01", baseSalary = 100, allowances = 0, deductions = 0, taxRate = 0.1 }, HttpStatusCode.Created);
        await PostAsync<System.Text.Json.JsonElement>(url,
            new { effectiveFrom = "2025-07-01", baseSalary = 200, allowances = 0, deductions = 0, taxRate = 0.1 }, HttpStatusCode.Created);
        await AssertProblemAsync(await Client.PostAsync(url, Body(
            new { effectiveFrom = "2025-07-01", baseSalary = 300, allowances = 0, deductions = 0, taxRate = 0.1 })), HttpStatusCode.Conflict);

        Page<System.Text.Json.JsonElement> history = await GetOkAsync<Page<System.Text.Json.JsonElement>>(url);
        history.Total.Should().Be(2);
        history.Items[1].GetProperty("effectiveTo").GetString().Should().Be("2025-06-30");
    }

    [Fact]
    public async Task Asset_create_assign_return_and_history()
    {
        Employee employee = await Data.AddEmployeeAsync();
        AssetDto asset = await PostAsync<AssetDto>("/api/assets",
            new { tag = "LAP-001", name = "Laptop", category = "IT", purchaseCost = 1200 }, HttpStatusCode.Created);
        asset.Status.Should().Be(AssetStatus.Available);

        AssetAssignmentDto assignment = await PostAsync<AssetAssignmentDto>(
            $"/api/assets/{asset.Id}/assign", new { employeeId = employee.Id, notes = "new hire" }, HttpStatusCode.OK);
        assignment.ReturnedAt.Should().BeNull();
        (await GetOkAsync<AssetDto>($"/api/assets/{asset.Id}")).Status.Should().Be(AssetStatus.Assigned);

        await AssertProblemAsync(
            await Client.PostAsync($"/api/assets/{asset.Id}/assign", Body(new { employeeId = employee.Id })), HttpStatusCode.Conflict);

        AssetAssignmentDto returned = await PostAsync<AssetAssignmentDto>($"/api/assets/{asset.Id}/return", null, HttpStatusCode.OK);
        returned.ReturnedAt.Should().NotBeNull();
        await AssertProblemAsync(await Client.PostAsync($"/api/assets/{asset.Id}/return", null), HttpStatusCode.Conflict);

        Page<AssetAssignmentDto> history = await GetOkAsync<Page<AssetAssignmentDto>>($"/api/assets/{asset.Id}/assignments");
        history.Total.Should().Be(1);
    }

    [Fact]
    public async Task Asset_list_update_and_validation()
    {
        AssetDto asset = await PostAsync<AssetDto>("/api/assets", new { tag = "MON-1", name = "Monitor", purchaseCost = 300 }, HttpStatusCode.Created);
        await AssertProblemAsync(await Client.PostAsync("/api/assets", Body(new { tag = "MON-1", name = "Dup", purchaseCost = 1 })), HttpStatusCode.Conflict);
        await AssertProblemAsync(await Client.PostAsync("/api/assets", Body(new { tag = "", name = "x", purchaseCost = 1 })), HttpStatusCode.BadRequest);

        HttpResponseMessage put = await Client.PutAsync($"/api/assets/{asset.Id}", Body(new { name = "Monitor 27", purchaseCost = 350, status = "InRepair" }));
        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        (await ReadAsync<AssetDto>(put)).Status.Should().Be(AssetStatus.InRepair);

        await AssertProblemAsync(
            await Client.PutAsync($"/api/assets/{asset.Id}", Body(new { name = "x", purchaseCost = 1, status = "Assigned" })), HttpStatusCode.Conflict);

        (await GetOkAsync<Page<AssetDto>>("/api/assets?status=InRepair&search=mon")).Total.Should().Be(1);
        await AssertProblemAsync(await Client.GetAsync($"/api/assets/{Guid.NewGuid()}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Audit_logs_filter_and_page()
    {
        Guid actor = Guid.NewGuid();
        await using (var db = NewContext())
        {
            db.AuditLogs.Add(new AuditLog { ActorId = actor, EntityName = "Employee", EntityId = "1", Action = "Update" });
            db.AuditLogs.Add(new AuditLog { ActorId = actor, EntityName = "Asset", EntityId = "2", Action = "Insert" });
            db.AuditLogs.Add(new AuditLog { ActorId = null, EntityName = "Employee", EntityId = "3", Action = "Insert" });
            await db.SaveChangesAsync();
        }

        (await GetOkAsync<Page<AuditLogDto>>("/api/audit-logs")).Total.Should().Be(3);
        (await GetOkAsync<Page<AuditLogDto>>("/api/audit-logs?entityName=Employee")).Total.Should().Be(2);
        (await GetOkAsync<Page<AuditLogDto>>($"/api/audit-logs?actorId={actor}")).Total.Should().Be(2);
        (await GetOkAsync<Page<AuditLogDto>>("/api/audit-logs?entityName=Employee&entityId=3")).Items.Should().ContainSingle();
        (await GetOkAsync<Page<AuditLogDto>>("/api/audit-logs?from=2999-01-01T00:00:00Z")).Total.Should().Be(0);
        (await GetOkAsync<Page<AuditLogDto>>("/api/audit-logs?page=2&pageSize=2")).Items.Should().HaveCount(1);
        await AssertProblemAsync(
            await Client.GetAsync("/api/audit-logs?from=2025-02-01T00:00:00Z&to=2025-01-01T00:00:00Z"), HttpStatusCode.BadRequest);
    }
}
