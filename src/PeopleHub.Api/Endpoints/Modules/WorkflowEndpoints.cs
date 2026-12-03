using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Workflows;

namespace PeopleHub.Api.Endpoints.Modules;

public sealed record WorkflowStepBody(
    [property: Required] WorkflowApproverType ApproverType, string? ApproverRoleName, Guid? ApproverEmployeeId, decimal? MinAmount);

public sealed record DefineWorkflowBody(
    [property: Required] WorkflowModuleType ModuleType,
    [property: Required, MaxLength(100)] string Name,
    [property: Required, MinLength(1)] IReadOnlyList<WorkflowStepBody> Steps);

public sealed record AdvanceWorkflowBody([property: Required] Guid ActorEmployeeId, [property: Required] bool Approve);

public static class WorkflowEndpoints
{
    public static WebApplication MapWorkflowEndpoints(this WebApplication app)
    {
        RouteGroupBuilder definitions = app.MapGroup("/api/workflows/definitions").WithTags("Workflows");

        definitions.MapGet("/", async (WorkflowModuleType? moduleType, IWorkflowEngine engine, CancellationToken ct) =>
                TypedResults.Ok(await engine.ListDefinitionsAsync(moduleType, ct)))
            .WithSummary("List workflow definitions, optionally for one module")
            .Produces<IReadOnlyList<WorkflowDefinitionDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        definitions.MapPost("/", async (DefineWorkflowBody body, IWorkflowEngine engine, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                var steps = body.Steps
                    .Select(s => new WorkflowStepInput(s.ApproverType, s.ApproverRoleName, s.ApproverEmployeeId, s.MinAmount))
                    .ToList();
                WorkflowDefinitionDto created = await engine.DefineAsync(
                    new DefineWorkflowRequest(body.ModuleType, body.Name, steps), ct);
                return Results.Created($"/api/workflows/definitions/{created.Id}", created);
            })
            .WithSummary("Define an ordered approval chain for a module; replaces that module's previously active one")
            .Produces<WorkflowDefinitionDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.AdminOnly);

        RouteGroupBuilder instances = app.MapGroup("/api/workflows/instances").WithTags("Workflows");

        instances.MapGet("/{id:guid}", async (Guid id, IWorkflowEngine engine, CancellationToken ct) =>
                TypedResults.Ok(await engine.GetInstanceAsync(id, ct)))
            .Produces<WorkflowInstanceDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        instances.MapPost("/{id:guid}/advance", async (Guid id, AdvanceWorkflowBody body, IWorkflowEngine engine, CancellationToken ct) =>
            {
                EndpointSupport.Validate(body);
                return TypedResults.Ok(await engine.AdvanceAsync(id, body.ActorEmployeeId, body.Approve, ct));
            })
            .WithSummary("Approve or reject the instance's current step")
            .Produces<WorkflowInstanceDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.ManagerOrAbove);

        return app;
    }
}
