using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Api.Auth;
using PeopleHub.Data;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

public sealed record CreateDepartmentRequest([property: Required, MaxLength(200)] string Name, string? Description);
public sealed record DepartmentResponse(Guid Id, string Name, string? Description);

public sealed record CreateDesignationRequest([property: Required, MaxLength(200)] string Title, int Level);
public sealed record DesignationResponse(Guid Id, string Title, int Level);

public sealed record CreateEmployeeRequest(
    [property: Required, MaxLength(50)] string Code,
    [property: Required] string FirstName,
    [property: Required] string LastName,
    [property: Required, EmailAddress] string Email,
    [property: Required] DateOnly HireDate,
    [property: Required] Guid DepartmentId,
    [property: Required] Guid DesignationId,
    string? Phone,
    Guid? ManagerId);

public sealed record EmployeeResponse(
    Guid Id, string Code, string FirstName, string LastName, string Email, DateOnly HireDate,
    EmployeeStatus Status, Guid DepartmentId, Guid DesignationId, Guid? ManagerId,
    string? Phone = null, DateOnly? DateOfBirth = null, DateOnly? TerminationDate = null, string? Version = null);

public sealed record UpdateEmployeeRequest(
    [property: Required] string FirstName,
    [property: Required] string LastName,
    [property: Required, EmailAddress] string Email,
    [property: Required] DateOnly HireDate,
    [property: Required] Guid DepartmentId,
    [property: Required] Guid DesignationId,
    string? Phone,
    DateOnly? DateOfBirth,
    Guid? ManagerId);

public sealed record TerminateEmployeeRequest(DateOnly? TerminationDate);

public sealed record UpdateDepartmentRequest([property: Required, MaxLength(150)] string Name, string? Description);
public sealed record UpdateDesignationRequest([property: Required, MaxLength(150)] string Title, int Level);

public sealed record UpdateProjectRequest(
    [property: Required] string Name,
    [property: Required] DateOnly StartDate,
    [property: Required] Guid ManagerId,
    string? Description,
    DateOnly? EndDate,
    decimal Budget,
    ProjectStatus Status);

public sealed record CreateProjectRequest(
    [property: Required, MaxLength(50)] string Code,
    [property: Required] string Name,
    [property: Required] DateOnly StartDate,
    [property: Required] Guid ManagerId,
    string? Description,
    decimal Budget);

public sealed record ProjectResponse(
    Guid Id, string Code, string Name, DateOnly StartDate, DateOnly? EndDate, ProjectStatus Status, Guid ManagerId, decimal Budget);

public sealed record CreateProjectAssignmentRequest(
    [property: Required] Guid EmployeeId,
    [property: Required] DateOnly StartDate,
    [property: Range(0.01, 100)] decimal AllocationPercent,
    string? Role,
    DateOnly? EndDate);

public sealed record ProjectAssignmentResponse(
    Guid Id, Guid ProjectId, Guid EmployeeId, string? Role, decimal AllocationPercent, DateOnly StartDate, DateOnly? EndDate);

public sealed record OrgChartNode(Guid Id, string Code, string FullName, IReadOnlyList<OrgChartNode> DirectReports);

/// <summary>Organization, people and project endpoints.</summary>
public static partial class ReferenceDataEndpoints
{
    public static IEndpointRouteBuilder MapReferenceDataEndpoints(this IEndpointRouteBuilder routes)
    {
        MapDepartments(routes.MapGroup("/api/departments").WithTags("Departments"));
        MapDesignations(routes.MapGroup("/api/designations").WithTags("Designations"));
        MapEmployees(routes.MapGroup("/api/employees").WithTags("Employees"));
        MapProjects(routes.MapGroup("/api/projects").WithTags("Projects"));
        MapOrgChart(routes);
        return routes;
    }

    private static DepartmentResponse ToResponse(Department d) => new(d.Id, d.Name, d.Description);
    private static DesignationResponse ToResponse(Designation d) => new(d.Id, d.Title, d.Level);
    private static ProjectResponse ToResponse(Project p) =>
        new(p.Id, p.Code, p.Name, p.StartDate, p.EndDate, p.Status, p.ManagerId, p.Budget);
    private static ProjectAssignmentResponse ToResponse(ProjectAssignment a) =>
        new(a.Id, a.ProjectId, a.EmployeeId, a.Role, a.AllocationPercent, a.StartDate, a.EndDate);
}

