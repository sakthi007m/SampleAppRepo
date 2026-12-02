using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using PeopleHub.Data.Entities;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ApiEmployeeTests : ApiTestBase
{
    public ApiEmployeeTests(DatabaseFixture fixture) : base(fixture) { }

    private async Task<EmployeeDto> CreateAsync(string? email = null)
    {
        Department dept = await Data.AddDepartmentAsync();
        Designation desig = await Data.AddDesignationAsync();
        return await PostAsync<EmployeeDto>("/api/employees", NewEmployeePayload(dept.Id, desig.Id, email), HttpStatusCode.Created);
    }

    private HttpRequestMessage Put(Guid id, object payload, string? ifMatch)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/employees/{id}") { Content = Body(payload) };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }
        return request;
    }

    private static object UpdatePayload(EmployeeDto e, string firstName) => new
    {
        firstName,
        lastName = e.LastName,
        email = e.Email,
        hireDate = "2024-01-15",
        departmentId = e.DepartmentId,
        designationId = e.DesignationId,
    };

    [Fact]
    public async Task Create_then_get_returns_employee_with_etag()
    {
        EmployeeDto created = await CreateAsync();
        created.Status.Should().Be(EmployeeStatus.Active);
        created.Version.Should().NotBeNullOrEmpty();

        HttpResponseMessage response = await Client.GetAsync($"/api/employees/{created.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag.Should().NotBeNull();
        response.Headers.ETag!.Tag.Should().Be($"\"{created.Version}\"");
    }

    [Fact]
    public async Task List_without_page_returns_plain_array_and_with_page_returns_envelope()
    {
        await CreateAsync();
        await CreateAsync();

        List<EmployeeDto> plain = await GetOkAsync<List<EmployeeDto>>("/api/employees");
        plain.Should().HaveCount(2);

        Page<EmployeeDto> paged = await GetOkAsync<Page<EmployeeDto>>("/api/employees?page=2&pageSize=1");
        paged.Total.Should().Be(2);
        paged.PageNumber.Should().Be(2);
        paged.PageSize.Should().Be(1);
        paged.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task List_filters_by_search_department_and_status()
    {
        Department dept = await Data.AddDepartmentAsync();
        Employee target = await Data.AddEmployeeAsync(dept.Id, code: "ZZ-FIND-ME");
        await Data.AddEmployeeAsync(dept.Id, status: EmployeeStatus.Terminated);
        await Data.AddEmployeeAsync();

        (await GetOkAsync<List<EmployeeDto>>("/api/employees?search=zz-find")).Select(e => e.Id).Should().Equal(target.Id);
        (await GetOkAsync<List<EmployeeDto>>($"/api/employees?departmentId={dept.Id}")).Should().HaveCount(2);
        (await GetOkAsync<List<EmployeeDto>>($"/api/employees?departmentId={dept.Id}&status=Terminated")).Should().HaveCount(1);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=1&pageSize=0")]
    [InlineData("page=1&pageSize=101")]
    public async Task Invalid_paging_returns_400_problem(string query)
    {
        await AssertProblemAsync(await Client.GetAsync("/api/employees?" + query), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Put_with_current_etag_updates_and_returns_new_etag()
    {
        EmployeeDto created = await CreateAsync();

        HttpResponseMessage response = await Client.SendAsync(Put(created.Id, UpdatePayload(created, "Grace"), $"\"{created.Version}\""));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        EmployeeDto updated = await ReadAsync<EmployeeDto>(response);
        updated.FirstName.Should().Be("Grace");
        updated.Version.Should().NotBe(created.Version);
        response.Headers.ETag!.Tag.Should().Be($"\"{updated.Version}\"");
    }

    [Fact]
    public async Task Put_with_stale_etag_returns_412()
    {
        EmployeeDto created = await CreateAsync();
        (await Client.SendAsync(Put(created.Id, UpdatePayload(created, "First"), $"\"{created.Version}\""))).EnsureSuccessStatusCode();

        HttpResponseMessage stale = await Client.SendAsync(Put(created.Id, UpdatePayload(created, "Second"), $"\"{created.Version}\""));
        await AssertProblemAsync(stale, HttpStatusCode.PreconditionFailed);

        EmployeeDto current = await GetOkAsync<EmployeeDto>($"/api/employees/{created.Id}");
        current.FirstName.Should().Be("First");
    }

    [Fact]
    public async Task Put_without_if_match_returns_428()
    {
        EmployeeDto created = await CreateAsync();
        await AssertProblemAsync(
            await Client.SendAsync(Put(created.Id, UpdatePayload(created, "Nope"), ifMatch: null)),
            HttpStatusCode.PreconditionRequired);
    }

    [Fact]
    public async Task Missing_employee_returns_404_problem()
    {
        await AssertProblemAsync(await Client.GetAsync($"/api/employees/{Guid.NewGuid()}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Duplicate_email_returns_409_problem()
    {
        EmployeeDto first = await CreateAsync();
        Department dept = await Data.AddDepartmentAsync();
        Designation desig = await Data.AddDesignationAsync();
        HttpResponseMessage response = await Client.PostAsync("/api/employees", Body(NewEmployeePayload(dept.Id, desig.Id, first.Email)));
        await AssertProblemAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_email_returns_400_problem()
    {
        Department dept = await Data.AddDepartmentAsync();
        Designation desig = await Data.AddDesignationAsync();
        HttpResponseMessage response = await Client.PostAsync("/api/employees", Body(NewEmployeePayload(dept.Id, desig.Id, "not-an-email")));
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Terminate_marks_employee_terminated_and_second_call_conflicts()
    {
        EmployeeDto created = await CreateAsync();
        EmployeeDto terminated = await PostAsync<EmployeeDto>(
            $"/api/employees/{created.Id}/terminate", new { terminationDate = "2025-06-30" }, HttpStatusCode.OK);
        terminated.Status.Should().Be(EmployeeStatus.Terminated);
        terminated.TerminationDate.Should().Be(new DateOnly(2025, 6, 30));

        await AssertProblemAsync(await Client.PostAsync($"/api/employees/{created.Id}/terminate", null), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Terminate_before_hire_date_returns_400()
    {
        EmployeeDto created = await CreateAsync();
        HttpResponseMessage response = await Client.PostAsync(
            $"/api/employees/{created.Id}/terminate", Body(new { terminationDate = "2020-01-01" }));
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Deactivate_then_activate_round_trips_status()
    {
        EmployeeDto created = await CreateAsync();
        (await PostAsync<EmployeeDto>($"/api/employees/{created.Id}/deactivate", null, HttpStatusCode.OK)).Status
            .Should().Be(EmployeeStatus.OnLeave);
        (await PostAsync<EmployeeDto>($"/api/employees/{created.Id}/activate", null, HttpStatusCode.OK)).Status
            .Should().Be(EmployeeStatus.Active);
    }

    [Fact]
    public async Task Terminate_with_stale_if_match_returns_412()
    {
        EmployeeDto created = await CreateAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/employees/{created.Id}/terminate");
        request.Headers.IfMatch.Add(new EntityTagHeaderValue("\"1\""));
        await AssertProblemAsync(await Client.SendAsync(request), HttpStatusCode.PreconditionFailed);
    }
}
