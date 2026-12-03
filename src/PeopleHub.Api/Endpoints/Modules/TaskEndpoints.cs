using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using PeopleHub.Api.Auth;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Interceptors;
using PeopleHub.Data.Modules.Identity;
using PeopleHub.Data.Modules.Tasks;
using PeopleHub.Data.Services;

namespace PeopleHub.Api.Endpoints;

public sealed record CreateTaskRequest(
    [property: Required, MaxLength(250)] string Title,
    [property: MaxLength(4000)] string? Description,
    Guid? AssigneeId,
    DateOnly? DueDate,
    [property: Range(0, 9999)] decimal? EstimatedHours,
    TaskPriority? Priority = null,
    Guid? ActorEmployeeId = null);

public sealed record UpdateTaskRequest(
    [property: MaxLength(250)] string? Title,
    [property: MaxLength(4000)] string? Description,
    DateOnly? DueDate,
    bool? ClearDueDate,
    [property: Range(0, 9999)] decimal? EstimatedHours,
    TaskPriority? Priority = null,
    [property: Range(0, 100)] int? ProgressPercent = null,
    Guid? ActorEmployeeId = null);

public sealed record AssignTaskRequest(Guid? AssigneeId, Guid? ActorEmployeeId = null);

public sealed record AddTaskCommentRequest(
    [property: Required, MaxLength(4000)] string Body, Guid? AuthorEmployeeId = null);

public sealed record TaskCommentResponse(Guid Id, Guid TaskId, Guid AuthorId, string Body, DateTimeOffset CreatedAt);

public sealed record TaskActivityResponse(
    Guid Id, Guid TaskId, Guid? ActorId, string Action, string? OldValue, string? NewValue, DateTimeOffset CreatedAt);

/// <summary>ActorEmployeeId is only used when the caller carries no employee identity (auth disabled).</summary>
public sealed record ChangeTaskStatusRequest([property: Required] WorkItemStatus Status, Guid? ActorEmployeeId);

public sealed record TaskResponse(
    Guid Id, Guid ProjectId, string Title, string? Description, Guid? AssigneeId, WorkItemStatus Status,
    DateOnly? DueDate, decimal EstimatedHours, bool IsOverdue, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    TaskPriority Priority, int ProgressPercent, string Version);

public sealed record TaskBoardResponse(
    Guid ProjectId, int Total, int Overdue, int Unassigned, IReadOnlyList<TaskStatusCount> ByStatus);

public static class TaskEndpoints
{
    public static IEndpointRouteBuilder MapTaskEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder projectTasks = app.MapGroup("/api/projects/{projectId:guid}/tasks").WithTags("Tasks");
        RouteGroupBuilder tasks = app.MapGroup("/api/tasks").WithTags("Tasks");

        projectTasks.MapPost("/", async (Guid projectId, CreateTaskRequest request, ITaskService service, HttpContext http, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                TaskDetails created = await service.CreateAsync(new CreateTaskCommand(
                    projectId, request.Title, request.Description, request.AssigneeId, request.DueDate, request.EstimatedHours ?? 0m,
                    request.Priority ?? TaskPriority.Medium, ResolveActorId(http, request.ActorEmployeeId)), ct);
                SetETag(http, created);
                return Results.Created($"/api/tasks/{created.Id}", ToResponse(created));
            })
            .WithSummary("Create a task in a project; an assignee must be an active member of the project")
            .Produces<TaskResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(PermissionCatalog.TasksManage);

        projectTasks.MapGet("/", (
                Guid projectId, Guid? assigneeId, WorkItemStatus? status, TaskPriority? priority, DateOnly? dueBefore, string? q, string? sort, bool? desc,
                int? page, int? pageSize, ITaskService service, CancellationToken ct) =>
            SearchAsync(service, new TaskQuery(projectId, assigneeId, status, priority, dueBefore, q, false, ParseSort(sort), desc ?? false), page, pageSize, ct))
            .WithSummary("List a project's tasks (filter by assignee, status, dueBefore, q; sort by dueDate|title|status|priority|createdAt|updatedAt)")
            .Produces<PagedResponse<TaskResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        projectTasks.MapGet("/board", async (Guid projectId, ITaskService service, CancellationToken ct) =>
            {
                ProjectTaskBoard board = await service.GetBoardAsync(projectId, ct);
                return TypedResults.Ok(new TaskBoardResponse(board.ProjectId, board.Total, board.Overdue, board.Unassigned, board.ByStatus));
            })
            .WithSummary("Task board summary: task counts per status, overdue and unassigned")
            .Produces<TaskBoardResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapGet("/", (
                Guid? projectId, Guid? assigneeId, WorkItemStatus? status, TaskPriority? priority, DateOnly? dueBefore, string? q, string? sort, bool? desc,
                int? page, int? pageSize, ITaskService service, CancellationToken ct) =>
            SearchAsync(service, new TaskQuery(projectId, assigneeId, status, priority, dueBefore, q, false, ParseSort(sort), desc ?? false), page, pageSize, ct))
            .WithSummary("List tasks filtered by project, assignee, status, priority, dueBefore and text (paged, sorted)")
            .Produces<PagedResponse<TaskResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapGet("/mine", (
                Guid? employeeId, WorkItemStatus? status, string? sort, bool? desc, int? page, int? pageSize,
                ITaskService service, HttpContext http, CancellationToken ct) =>
            {
                Guid? me = ResolveActorId(http, employeeId)
                    ?? throw new PeopleHubDomainException("The current employee is unknown; supply query parameter 'employeeId'.");
                return SearchAsync(service, new TaskQuery(null, me, status, null, null, null, false, ParseSort(sort), desc ?? false), page, pageSize, ct);
            })
            .WithSummary("Tasks assigned to the calling employee (employeeId query parameter when the caller has no identity)")
            .Produces<PagedResponse<TaskResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapGet("/overdue", (
                Guid? projectId, Guid? assigneeId, int? page, int? pageSize, ITaskService service, CancellationToken ct) =>
            SearchAsync(service, new TaskQuery(projectId, assigneeId, null, null, null, null, true, TaskSortField.DueDate, false), page, pageSize, ct))
            .WithSummary("Open tasks whose due date has passed, oldest due date first")
            .Produces<PagedResponse<TaskResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapGet("/{id:guid}/comments", async (Guid id, int? page, int? pageSize, ITaskService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                PagedResult<TaskCommentDetails> result = await service.ListCommentsAsync(id, paging.Page, paging.PageSize, ct);
                return TypedResults.Ok(new PagedResponse<TaskCommentResponse>(
                    result.Items.Select(c => new TaskCommentResponse(c.Id, c.TaskId, c.AuthorId, c.Body, c.CreatedAt)).ToList(),
                    result.TotalCount, result.Page, result.PageSize));
            })
            .WithSummary("List a task's comments, oldest first (paged)")
            .Produces<PagedResponse<TaskCommentResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapPost("/{id:guid}/comments", async (Guid id, AddTaskCommentRequest request, ITaskService service, HttpContext http, CancellationToken ct) =>
            {
                EndpointSupport.Validate(request);
                Guid author = ResolveActorId(http, request.AuthorEmployeeId)
                    ?? throw new PeopleHubDomainException("The commenting employee is unknown; supply 'authorEmployeeId'.");
                TaskCommentDetails c = await service.AddCommentAsync(id, author, request.Body, ct);
                return Results.Created($"/api/tasks/{id}/comments", new TaskCommentResponse(c.Id, c.TaskId, c.AuthorId, c.Body, c.CreatedAt));
            })
            .WithSummary("Add a comment (author is the caller's employee, or authorEmployeeId when the caller has no identity)")
            .Produces<TaskCommentResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapGet("/{id:guid}/activity", async (Guid id, int? page, int? pageSize, ITaskService service, CancellationToken ct) =>
            {
                PageRequest paging = PageRequest.From(page, pageSize);
                PagedResult<TaskActivityDetails> result = await service.ListActivityAsync(id, paging.Page, paging.PageSize, ct);
                return TypedResults.Ok(new PagedResponse<TaskActivityResponse>(
                    result.Items.Select(a => new TaskActivityResponse(a.Id, a.TaskId, a.ActorId, a.Action, a.OldValue, a.NewValue, a.CreatedAt)).ToList(),
                    result.TotalCount, result.Page, result.PageSize));
            })
            .WithSummary("Task history (Created, StatusChanged, Reassigned, PriorityChanged, ProgressChanged, ..., CommentAdded), newest first")
            .Produces<PagedResponse<TaskActivityResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapGet("/{id:guid}", async (Guid id, ITaskService service, HttpContext http, CancellationToken ct) =>
            {
                TaskDetails task = await service.GetAsync(id, ct);
                SetETag(http, task);
                return TypedResults.Ok(ToResponse(task));
            })
            .WithSummary("Get a task; the ETag header is the version for If-Match")
            .Produces<TaskResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        tasks.MapPut("/{id:guid}", (Guid id, UpdateTaskRequest request, ITaskService service, HttpContext http, CancellationToken ct) =>
            WithIfMatchAsync(http, required: true, async version =>
            {
                EndpointSupport.Validate(request);
                return await service.UpdateAsync(id,
                    new UpdateTaskCommand(request.Title, request.Description, request.DueDate, request.ClearDueDate ?? false, request.EstimatedHours,
                        request.Priority, request.ProgressPercent, ResolveActorId(http, request.ActorEmployeeId)),
                    version, ct);
            }))
            .WithSummary("Update title, description, due date, estimate, priority or progress (requires If-Match; 412 when stale, 428 when missing)")
            .Produces<TaskResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired)
            .RequireAuthorization(PermissionCatalog.TasksManage);

        tasks.MapPut("/{id:guid}/assignee", (Guid id, AssignTaskRequest request, ITaskService service, HttpContext http, CancellationToken ct) =>
            WithIfMatchAsync(http, required: true, version => service.AssignAsync(id, request.AssigneeId, version, ResolveActorId(http, request.ActorEmployeeId), ct)))
            .WithSummary("Assign or reassign a task (null unassigns); the assignee must be an active project member")
            .Produces<TaskResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired)
            .RequireAuthorization(PermissionCatalog.TasksManage);

        tasks.MapPost("/{id:guid}/status", (Guid id, ChangeTaskStatusRequest request, ITaskService service, HttpContext http, CancellationToken ct) =>
            WithIfMatchAsync(http, required: false, version =>
            {
                Guid? actorId = ResolveActorId(http, request.ActorEmployeeId);
                TaskActor actor = new(actorId, IsManagerOrAbove(http, actorId));
                return service.ChangeStatusAsync(id, request.Status, actor, version, ct);
            }))
            .WithSummary("Change status (Todo>InProgress>Blocked|InReview|Done, InReview>Done|InProgress, Blocked>InProgress, Cancelled from any open status); assignee or manager only; If-Match optional")
            .Produces<TaskResponse>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .RequireAuthorization(PeopleHubPolicies.Authenticated);

        return app;
    }

    private static async Task<IResult> SearchAsync(
        ITaskService service, TaskQuery query, int? page, int? pageSize, CancellationToken ct)
    {
        PageRequest paging = PageRequest.From(page, pageSize);
        PagedResult<TaskDetails> result = await service.SearchAsync(query, paging.Page, paging.PageSize, ct);
        return Results.Ok(new PagedResponse<TaskResponse>(
            result.Items.Select(ToResponse).ToList(), result.TotalCount, result.Page, result.PageSize));
    }

    private static TaskSortField ParseSort(string? sort)
    {
        if (string.IsNullOrWhiteSpace(sort)) return TaskSortField.DueDate;
        if (Enum.TryParse(sort, ignoreCase: true, out TaskSortField field) && Enum.IsDefined(field)) return field;
        throw new PeopleHubDomainException(
            $"Query parameter 'sort' must be one of: {string.Join(", ", Enum.GetNames<TaskSortField>())}.");
    }

    /// <summary>Reads If-Match, runs the operation and maps version failures to 412 / 428.</summary>
    private static async Task<IResult> WithIfMatchAsync(HttpContext http, bool required, Func<string?, Task<TaskDetails>> operation)
    {
        string header = http.Request.Headers.IfMatch.ToString();
        string? version = null;
        if (string.IsNullOrWhiteSpace(header))
        {
            if (required)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status428PreconditionRequired,
                    title: "Precondition required",
                    detail: "This operation requires an If-Match header with the ETag returned by a previous read.");
            }
        }
        else if (header.Trim() != "*")
        {
            string token = header.Trim();
            if (token.StartsWith("W/", StringComparison.Ordinal)) token = token[2..];
            version = token.Trim('"');
        }

        try
        {
            TaskDetails result = await operation(version);
            SetETag(http, result);
            return Results.Ok(ToResponse(result));
        }
        catch (TaskVersionMismatchException)
        {
            return EndpointSupport.ConcurrencyConflict();
        }
    }

    private static Guid? ResolveActorId(HttpContext http, Guid? supplied)
    {
        if (Guid.TryParse(http.User.FindFirstValue("employee_id"), out Guid claimId)) return claimId;
        Guid? fromActor = http.RequestServices.GetService<ICurrentActor>()?.ActorId;
        return fromActor ?? supplied;
    }

    private static bool IsManagerOrAbove(HttpContext http, Guid? actorId)
    {
        if (http.User.IsInRole(PeopleHubRoles.Manager) || http.User.IsInRole(PeopleHubRoles.HR) || http.User.IsInRole(PeopleHubRoles.Admin))
        {
            return true;
        }
        // With authentication disabled and no identity at all the API is open, so there is nobody to restrict.
        bool authEnabled = http.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Auth:Enabled");
        return !authEnabled && actorId is null;
    }

    private static void SetETag(HttpContext http, TaskDetails task) =>
        http.Response.Headers.ETag = $"\"{task.Version}\"";

    private static TaskResponse ToResponse(TaskDetails t) => new(
        t.Id, t.ProjectId, t.Title, t.Description, t.AssigneeId, t.Status, t.DueDate, t.EstimatedHours,
        t.IsOverdue, t.CreatedAt, t.UpdatedAt, t.Priority, t.ProgressPercent, t.Version);
}
