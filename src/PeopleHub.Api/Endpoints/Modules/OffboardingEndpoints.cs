using PeopleHub.Api.Auth;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Offboarding;

namespace PeopleHub.Api.Endpoints.Modules;

public static class OffboardingEndpoints
{
    public static WebApplication MapOffboardingEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/offboarding").WithTags("Offboarding");

        group.MapGet("/employees/{employeeId:guid}", async (Guid employeeId, IOffboardingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListChecklistsAsync(employeeId, ct)))
            .WithSummary("Offboarding checklists with tasks for an employee (auto-created when the employee is terminated)")
            .Produces<IReadOnlyList<OffboardingChecklistView>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PermissionCatalog.OffboardingManage);

        group.MapPost("/tasks/{id:guid}/complete", async (Guid id, IOffboardingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CompleteTaskAsync(id, ct)))
            .WithSummary("Complete a Pending offboarding task")
            .Produces<OffboardingTaskView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.OffboardingManage);

        group.MapPost("/tasks/{id:guid}/skip", async (Guid id, IOffboardingService service, CancellationToken ct) =>
                TypedResults.Ok(await service.SkipTaskAsync(id, ct)))
            .WithSummary("Skip a Pending offboarding task")
            .Produces<OffboardingTaskView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.OffboardingManage);

        return app;
    }
}
