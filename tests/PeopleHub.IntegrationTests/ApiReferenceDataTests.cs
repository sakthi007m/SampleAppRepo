using System.Net;
using FluentAssertions;
using PeopleHub.Data.Entities;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ApiReferenceDataTests : ApiTestBase
{
    public ApiReferenceDataTests(DatabaseFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Department_crud_with_conflict_when_in_use()
    {
        NamedDto created = await PostAsync<NamedDto>("/api/departments", new { name = "Engineering" }, HttpStatusCode.Created);

        HttpResponseMessage put = await Client.PutAsync($"/api/departments/{created.Id}", Body(new { name = "Platform", description = "d" }));
        put.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<NamedDto>(put)).Name.Should().Be("Platform");

        // In use -> 409
        Designation desig = await Data.AddDesignationAsync();
        await Data.AddEmployeeAsync(created.Id, desig.Id);
        await AssertProblemAsync(await Client.DeleteAsync($"/api/departments/{created.Id}"), HttpStatusCode.Conflict);

        // Unused -> 204, then 404
        NamedDto unused = await PostAsync<NamedDto>("/api/departments", new { name = "Unused" }, HttpStatusCode.Created);
        (await Client.DeleteAsync($"/api/departments/{unused.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AssertProblemAsync(await Client.GetAsync($"/api/departments/{unused.Id}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Department_duplicate_name_returns_409_and_empty_name_400()
    {
        await PostAsync<NamedDto>("/api/departments", new { name = "Dup" }, HttpStatusCode.Created);
        await AssertProblemAsync(await Client.PostAsync("/api/departments", Body(new { name = "Dup" })), HttpStatusCode.Conflict);
        await AssertProblemAsync(await Client.PostAsync("/api/departments", Body(new { name = "  " })), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Department_list_is_array_by_default_and_envelope_with_page()
    {
        await PostAsync<NamedDto>("/api/departments", new { name = "A" }, HttpStatusCode.Created);
        await PostAsync<NamedDto>("/api/departments", new { name = "B" }, HttpStatusCode.Created);

        (await GetOkAsync<List<NamedDto>>("/api/departments")).Should().HaveCount(2);
        Page<NamedDto> page = await GetOkAsync<Page<NamedDto>>("/api/departments?page=1&pageSize=1");
        page.Total.Should().Be(2);
        page.Items.Should().ContainSingle().Which.Name.Should().Be("A");
    }

    [Fact]
    public async Task Designation_update_and_delete_in_use_conflict()
    {
        NamedDto created = await PostAsync<NamedDto>("/api/designations", new { title = "Engineer", level = 2 }, HttpStatusCode.Created);
        HttpResponseMessage put = await Client.PutAsync($"/api/designations/{created.Id}", Body(new { title = "Senior Engineer", level = 3 }));
        put.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<NamedDto>(put)).Title.Should().Be("Senior Engineer");

        Department dept = await Data.AddDepartmentAsync();
        await Data.AddEmployeeAsync(dept.Id, created.Id);
        await AssertProblemAsync(await Client.DeleteAsync($"/api/designations/{created.Id}"), HttpStatusCode.Conflict);
        await AssertProblemAsync(await Client.PutAsync($"/api/designations/{Guid.NewGuid()}", Body(new { title = "x", level = 1 })), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Project_update_and_assignment_lifecycle()
    {
        Employee manager = await Data.AddEmployeeAsync();
        Employee worker = await Data.AddEmployeeAsync();
        ProjectDto project = await PostAsync<ProjectDto>("/api/projects",
            new { code = "PRJ-1", name = "Alpha", startDate = "2025-01-01", managerId = manager.Id, budget = 1000 }, HttpStatusCode.Created);

        HttpResponseMessage put = await Client.PutAsync($"/api/projects/{project.Id}", Body(new
        {
            name = "Alpha 2", startDate = "2025-01-01", managerId = manager.Id, budget = 2500, status = "OnHold",
        }));
        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        ProjectDto updated = await ReadAsync<ProjectDto>(put);
        updated.Name.Should().Be("Alpha 2");
        updated.Status.Should().Be(ProjectStatus.OnHold);
        updated.Budget.Should().Be(2500);

        AssignmentDto assignment = await PostAsync<AssignmentDto>($"/api/projects/{project.Id}/assignments",
            new { employeeId = worker.Id, startDate = "2025-01-01", allocationPercent = 50 }, HttpStatusCode.Created);

        Page<AssignmentDto> list = await GetOkAsync<Page<AssignmentDto>>($"/api/projects/{project.Id}/assignments");
        list.Total.Should().Be(1);
        list.Items.Single().Id.Should().Be(assignment.Id);

        (await Client.DeleteAsync($"/api/projects/{project.Id}/assignments/{assignment.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AssertProblemAsync(await Client.DeleteAsync($"/api/projects/{project.Id}/assignments/{assignment.Id}"), HttpStatusCode.NotFound);
        (await GetOkAsync<Page<AssignmentDto>>($"/api/projects/{project.Id}/assignments")).Total.Should().Be(0);
    }

    [Fact]
    public async Task Project_update_with_end_before_start_returns_400_and_unknown_project_404()
    {
        Employee manager = await Data.AddEmployeeAsync();
        ProjectDto project = await PostAsync<ProjectDto>("/api/projects",
            new { code = "PRJ-2", name = "Beta", startDate = "2025-01-01", managerId = manager.Id }, HttpStatusCode.Created);

        object bad = new { name = "x", startDate = "2025-02-01", endDate = "2025-01-01", managerId = manager.Id, budget = 1, status = "Active" };
        await AssertProblemAsync(await Client.PutAsync($"/api/projects/{project.Id}", Body(bad)), HttpStatusCode.BadRequest);
        await AssertProblemAsync(await Client.PutAsync($"/api/projects/{Guid.NewGuid()}", Body(new
        {
            name = "x", startDate = "2025-01-01", managerId = manager.Id, budget = 1, status = "Active",
        })), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Timesheet_list_filters_and_pages()
    {
        Employee a = await Data.AddEmployeeAsync();
        Employee b = await Data.AddEmployeeAsync();
        await using (var db = NewContext())
        {
            db.Timesheets.Add(new Timesheet { EmployeeId = a.Id, WeekStartDate = new DateOnly(2025, 3, 3), Status = TimesheetStatus.Draft });
            db.Timesheets.Add(new Timesheet { EmployeeId = a.Id, WeekStartDate = new DateOnly(2025, 3, 10), Status = TimesheetStatus.Submitted });
            db.Timesheets.Add(new Timesheet { EmployeeId = b.Id, WeekStartDate = new DateOnly(2025, 3, 3), Status = TimesheetStatus.Submitted });
            await db.SaveChangesAsync();
        }

        (await GetOkAsync<Page<TimesheetListDto>>($"/api/timesheets?employeeId={a.Id}")).Total.Should().Be(2);
        (await GetOkAsync<Page<TimesheetListDto>>("/api/timesheets?status=Submitted")).Total.Should().Be(2);
        (await GetOkAsync<Page<TimesheetListDto>>("/api/timesheets?weekStart=2025-03-03")).Total.Should().Be(2);

        Page<TimesheetListDto> page = await GetOkAsync<Page<TimesheetListDto>>($"/api/timesheets?employeeId={a.Id}&page=1&pageSize=1");
        page.Total.Should().Be(2);
        page.Items.Should().ContainSingle().Which.WeekStartDate.Should().Be(new DateOnly(2025, 3, 10)); // newest first

        await AssertProblemAsync(await Client.GetAsync("/api/timesheets?pageSize=500"), HttpStatusCode.BadRequest);
    }
}
