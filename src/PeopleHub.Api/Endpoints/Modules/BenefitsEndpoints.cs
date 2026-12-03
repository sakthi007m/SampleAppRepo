using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Benefits;
using PeopleHub.Data.Modules.Identity;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record BenefitPlanBody(
    [property: Required, MaxLength(150)] string Name,
    [property: Required] BenefitPlanType PlanType,
    [property: MaxLength(1000)] string? Description,
    [property: Range(0, double.MaxValue)] decimal EmployerCostPerMonth,
    [property: Range(0, double.MaxValue)] decimal EmployeeCostPerMonth,
    bool IsActive = true);

public sealed record DependentBody(
    [property: Required] Guid EmployeeId,
    [property: Required, MaxLength(100)] string FirstName,
    [property: Required, MaxLength(100)] string LastName,
    [property: Required, MaxLength(50)] string Relationship,
    DateOnly? DateOfBirth);

public sealed record BenefitEnrollmentBody(
    [property: Required] Guid EmployeeId,
    [property: Required] Guid BenefitPlanId,
    Guid? DependentId,
    [property: Required] DateOnly EffectiveFrom);

public sealed record TerminateEnrollmentBody([property: Required] DateOnly EffectiveTo);

public static class BenefitsEndpoints
{
    public static WebApplication MapBenefitsEndpoints(this WebApplication app)
    {
        RouteGroupBuilder plans = app.MapGroup("/api/benefit-plans").WithTags("Benefits");

        plans.MapGet("/", async (bool? activeOnly, IBenefitsService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListPlansAsync(activeOnly ?? false, ct)))
            .Produces<IReadOnlyList<BenefitPlanDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        plans.MapPost("/", async (BenefitPlanBody body, IBenefitsService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var created = await service.CreatePlanAsync(new BenefitPlanInput(
                    body.Name, body.PlanType, body.Description, body.EmployerCostPerMonth, body.EmployeeCostPerMonth, body.IsActive), ct);
                return Results.Created($"/api/benefit-plans/{created.Id}", created);
            })
            .Produces<BenefitPlanDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.BenefitsManage);

        plans.MapPut("/{id:guid}", async (Guid id, BenefitPlanBody body, IBenefitsService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                return TypedResults.Ok(await service.UpdatePlanAsync(id, new BenefitPlanInput(
                    body.Name, body.PlanType, body.Description, body.EmployerCostPerMonth, body.EmployeeCostPerMonth, body.IsActive), ct));
            })
            .Produces<BenefitPlanDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.BenefitsManage);

        RouteGroupBuilder dependents = app.MapGroup("/api/dependents").WithTags("Benefits");

        dependents.MapGet("/", async (Guid employeeId, IBenefitsService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListDependentsAsync(employeeId, ct)))
            .Produces<IReadOnlyList<DependentDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        dependents.MapPost("/", async (DependentBody body, IBenefitsService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var created = await service.AddDependentAsync(
                    new DependentInput(body.EmployeeId, body.FirstName, body.LastName, body.Relationship, body.DateOfBirth), ct);
                return Results.Created($"/api/dependents/{created.Id}", created);
            })
            .Produces<DependentDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        dependents.MapDelete("/{id:guid}", async (Guid id, IBenefitsService service, CancellationToken ct) =>
            {
                await service.DeleteDependentAsync(id, ct);
                return Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.BenefitsManage);

        RouteGroupBuilder enrollments = app.MapGroup("/api/benefit-enrollments").WithTags("Benefits");

        enrollments.MapGet("/", async (Guid employeeId, IBenefitsService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListEnrollmentsAsync(employeeId, ct)))
            .Produces<IReadOnlyList<BenefitEnrollmentDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        enrollments.MapPost("/", async (BenefitEnrollmentBody body, IBenefitsService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var created = await service.EnrollAsync(
                    new BenefitEnrollmentInput(body.EmployeeId, body.BenefitPlanId, body.DependentId, body.EffectiveFrom), ct);
                return Results.Created($"/api/benefit-enrollments/{created.Id}", created);
            })
            .Produces<BenefitEnrollmentDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.BenefitsManage);

        enrollments.MapPost("/{id:guid}/terminate", async (Guid id, TerminateEnrollmentBody body, IBenefitsService service, CancellationToken ct) =>
                TypedResults.Ok(await service.TerminateEnrollmentAsync(id, body.EffectiveTo, ct)))
            .Produces<BenefitEnrollmentDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.BenefitsManage);

        return app;
    }
}
