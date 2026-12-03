using System.ComponentModel.DataAnnotations;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Performance;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

public sealed record GoalCreateRequest(
    Guid? EmployeeId,
    [property: Required, MaxLength(250)] string Title,
    [property: MaxLength(4000)] string? Description,
    DateOnly? DueDate);

public sealed record GoalUpdateRequest(
    [property: Required, MaxLength(250)] string Title,
    [property: MaxLength(4000)] string? Description,
    DateOnly? DueDate);

public sealed record GoalProgressRequest([property: Range(0, 100)] decimal ProgressPercent);

public sealed record GoalStatusRequest(GoalStatus Status);

/// <summary>Either CycleId (the period comes from the cycle) or both PeriodStart and PeriodEnd.</summary>
public sealed record ReviewCreateRequest(
    [property: Required] Guid EmployeeId,
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    Guid? CycleId = null);

public sealed record ReviewCycleRequest(
    [property: Required, MaxLength(100)] string Name,
    [property: Required] DateOnly PeriodStart,
    [property: Required] DateOnly PeriodEnd,
    [property: Required] DateOnly SelfAssessmentDueOn,
    [property: Required] DateOnly ManagerReviewDueOn);

public sealed record ReviewSelfAssessmentRequest([property: Required, MinLength(1), MaxLength(1800)] string SelfAssessment);

public sealed record ReviewManagerFeedbackRequest(
    [property: Required, MinLength(1), MaxLength(1800)] string Feedback,
    [property: Range(0, 10)] decimal? Rating);

public static class PerformanceEndpoints
{
    public static IEndpointRouteBuilder MapPerformanceEndpoints(this IEndpointRouteBuilder routes)
    {
        RouteGroupBuilder group = routes.MapGroup("/api/performance").WithTags("Performance");
        MapGoals(group);
        MapReviews(group);
        MapCycles(group);
        return routes;
    }

    private static PerformanceActor ActorOf(HttpContext http) =>
        new(ModuleCallerContext.GetActorId(http), ModuleCallerContext.IsHrOrAdmin(http));

    private static void MapGoals(RouteGroupBuilder group)
    {
        group.MapPost("/goals", async (GoalCreateRequest request, HttpContext http, IGoalService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                PerformanceActor actor = ActorOf(http);
                GoalDto goal = await service.CreateAsync(actor, request.EmployeeId ?? actor.EmployeeId, request.Title, request.Description, request.DueDate, ct);
                return TypedResults.Created($"/api/performance/goals/{goal.Id}", goal);
            })
            .WithSummary("Create a goal for the caller or (as manager/HR) for an employee")
            .Produces<GoalDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/goals/team", async (GoalStatus? status, int? page, int? pageSize, HttpContext http, IGoalService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(
                    await service.ListTeamAsync(ActorOf(http), status, paging.Page, paging.PageSize, ct)));
            })
            .WithSummary("Goals of the caller's direct reports (all employees for HR/Admin)")
            .Produces<PagedResponse<GoalDto>>()
            .RequireAuthorization(PermissionCatalog.PerformanceManage);

        group.MapGet("/employees/{employeeId:guid}/goals", async (
                Guid employeeId, GoalStatus? status, int? page, int? pageSize, HttpContext http, IGoalService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(
                    await service.ListForEmployeeAsync(ActorOf(http), employeeId, status, paging.Page, paging.PageSize, ct)));
            })
            .WithSummary("Goals of one employee (self, their manager, or HR/Admin)")
            .Produces<PagedResponse<GoalDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/goals/{id:guid}", async (Guid id, HttpContext http, IGoalService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(ActorOf(http), id, ct)))
            .WithSummary("Get a goal")
            .Produces<GoalDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/goals/{id:guid}", async (Guid id, GoalUpdateRequest request, HttpContext http, IGoalService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.UpdateAsync(ActorOf(http), id, request.Title, request.Description, request.DueDate, ModuleCallerContext.GetIfMatch(http), ct));
            })
            .WithSummary("Update a goal's title, description and due date")
            .Produces<GoalDto>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/goals/{id:guid}/progress", async (Guid id, GoalProgressRequest request, HttpContext http, IGoalService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.UpdateProgressAsync(ActorOf(http), id, request.ProgressPercent, ModuleCallerContext.GetIfMatch(http), ct));
            })
            .WithSummary("Update goal progress (0-100)")
            .Produces<GoalDto>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/goals/{id:guid}/status", async (Guid id, GoalStatusRequest request, HttpContext http, IGoalService service, CancellationToken ct) =>
                TypedResults.Ok(await service.SetStatusAsync(ActorOf(http), id, request.Status, ModuleCallerContext.GetIfMatch(http), ct)))
            .WithSummary("Change goal status (NotStarted to InProgress to Completed, or Cancelled)")
            .Produces<GoalDto>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapDelete("/goals/{id:guid}", async (Guid id, HttpContext http, IGoalService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(ActorOf(http), id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Delete a goal")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);
    }

    private static void MapCycles(RouteGroupBuilder group)
    {
        group.MapGet("/cycles", async (int? page, int? pageSize, IReviewCycleService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(await service.ListAsync(paging.Page, paging.PageSize, ct)));
            })
            .WithSummary("List review cycles, newest first")
            .Produces<PagedResponse<ReviewCycleDto>>()
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/cycles/{id:guid}", async (Guid id, IReviewCycleService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .WithSummary("Get a review cycle")
            .Produces<ReviewCycleDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPost("/cycles", async (ReviewCycleRequest request, HttpContext http, IReviewCycleService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                ReviewCycleDto cycle = await service.CreateAsync(ActorOf(http), ToInput(request), ct);
                return TypedResults.Created($"/api/performance/cycles/{cycle.Id}", cycle);
            })
            .WithSummary("Create a review cycle (HR/Admin)")
            .Produces<ReviewCycleDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PerformanceManage);

        group.MapPut("/cycles/{id:guid}", async (Guid id, ReviewCycleRequest request, HttpContext http, IReviewCycleService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.UpdateAsync(ActorOf(http), id, ToInput(request), ModuleCallerContext.GetIfMatch(http), ct));
            })
            .WithSummary("Update a review cycle (HR/Admin); send If-Match with the version to detect conflicts")
            .Produces<ReviewCycleDto>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PerformanceManage);

        group.MapDelete("/cycles/{id:guid}", async (Guid id, HttpContext http, IReviewCycleService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(ActorOf(http), id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Delete a review cycle that has no reviews (HR/Admin)")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PerformanceManage);
    }

    private static ReviewCycleInput ToInput(ReviewCycleRequest r) =>
        new(r.Name, r.PeriodStart, r.PeriodEnd, r.SelfAssessmentDueOn, r.ManagerReviewDueOn);

    private static void MapReviews(RouteGroupBuilder group)
    {
        group.MapPost("/reviews", async (ReviewCreateRequest request, HttpContext http, IReviewService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                ReviewDto review;
                if (request.CycleId is Guid cycleId)
                {
                    review = await service.CreateForCycleAsync(ActorOf(http), request.EmployeeId, cycleId, ct);
                }
                else if (request.PeriodStart is DateOnly start && request.PeriodEnd is DateOnly end)
                {
                    review = await service.CreateAsync(ActorOf(http), request.EmployeeId, start, end, ct);
                }
                else
                {
                    throw new InvalidPerformanceException("Provide either cycleId, or both periodStart and periodEnd.");
                }
                return TypedResults.Created($"/api/performance/reviews/{review.Id}", review);
            })
            .WithSummary("Create a draft review for an employee and period (their manager or HR/Admin)")
            .Produces<ReviewDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PerformanceManage);

        group.MapGet("/reviews/team", async (ReviewStatus? status, int? page, int? pageSize, HttpContext http, IReviewService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(
                    await service.ListTeamAsync(ActorOf(http), status, paging.Page, paging.PageSize, ct)));
            })
            .WithSummary("Reviews of the caller's direct reports (all employees for HR/Admin)")
            .Produces<PagedResponse<ReviewDto>>()
            .RequireAuthorization(PermissionCatalog.PerformanceManage);

        group.MapGet("/employees/{employeeId:guid}/reviews", async (
                Guid employeeId, int? page, int? pageSize, HttpContext http, IReviewService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                return TypedResults.Ok(ModuleCallerContext.ToResponse(
                    await service.ListHistoryAsync(ActorOf(http), employeeId, paging.Page, paging.PageSize, ct)));
            })
            .WithSummary("Review history of one employee (self, their manager, or HR/Admin)")
            .Produces<PagedResponse<ReviewDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapGet("/reviews/{id:guid}", async (Guid id, HttpContext http, IReviewService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(ActorOf(http), id, ct)))
            .WithSummary("Get a review")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/reviews/{id:guid}/self-assessment", async (Guid id, ReviewSelfAssessmentRequest request, HttpContext http, IReviewService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.SubmitSelfAssessmentAsync(ActorOf(http), id, request.SelfAssessment, ModuleCallerContext.GetIfMatch(http), ct));
            })
            .WithSummary("Write the self-assessment (the reviewed employee, while the review is a draft)")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        group.MapPut("/reviews/{id:guid}/manager-feedback", async (Guid id, ReviewManagerFeedbackRequest request, HttpContext http, IReviewService service, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                return TypedResults.Ok(await service.SetManagerFeedbackAsync(ActorOf(http), id, request.Feedback, request.Rating, ModuleCallerContext.GetIfMatch(http), ct));
            })
            .WithSummary("Write manager feedback and an optional hand-entered rating (reviewer, while the review is a draft)")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PerformanceManage);

        group.MapPost("/reviews/{id:guid}/finalize", async (Guid id, HttpContext http, IReviewService service, CancellationToken ct) =>
                TypedResults.Ok(await service.FinalizeAsync(ActorOf(http), id, ModuleCallerContext.GetIfMatch(http), ct)))
            .WithSummary("Finalize a review; it is immutable afterwards")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PermissionCatalog.PerformanceManage);

        group.MapPost("/reviews/{id:guid}/acknowledge", async (Guid id, HttpContext http, IReviewService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AcknowledgeAsync(ActorOf(http), id, ModuleCallerContext.GetIfMatch(http), ct)))
            .WithSummary("Acknowledge a finalized review (the reviewed employee)")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);
    }
}
