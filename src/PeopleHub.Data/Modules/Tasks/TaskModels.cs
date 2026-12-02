using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Tasks;

/// <summary>
/// Who is performing a task operation. EmployeeId is null when unknown; IsManagerOrAbove is true for
/// Manager/HR/Admin callers (decided by the API layer from role claims).
/// </summary>
public sealed record TaskActor(Guid? EmployeeId, bool IsManagerOrAbove);

public sealed record CreateTaskCommand(
    Guid ProjectId, string Title, string? Description, Guid? AssigneeId, DateOnly? DueDate, decimal EstimatedHours = 0m,
    TaskPriority Priority = TaskPriority.Medium, Guid? ActorId = null);

/// <summary>Null fields are left unchanged; set ClearDueDate to remove the due date.</summary>
public sealed record UpdateTaskCommand(
    string? Title, string? Description, DateOnly? DueDate, bool ClearDueDate, decimal? EstimatedHours,
    TaskPriority? Priority = null, int? ProgressPercent = null, Guid? ActorId = null);

public sealed record TaskDetails(
    Guid Id, Guid ProjectId, string Title, string? Description, Guid? AssigneeId, WorkItemStatus Status,
    DateOnly? DueDate, decimal EstimatedHours, bool IsOverdue, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    TaskPriority Priority, int ProgressPercent, string Version);

public sealed record TaskCommentDetails(Guid Id, Guid TaskId, Guid AuthorId, string Body, DateTimeOffset CreatedAt);

public sealed record TaskActivityDetails(
    Guid Id, Guid TaskId, Guid? ActorId, string Action, string? OldValue, string? NewValue, DateTimeOffset CreatedAt);

public enum TaskSortField { DueDate, Title, Status, CreatedAt, UpdatedAt, Priority }

public sealed record TaskQuery(
    Guid? ProjectId = null,
    Guid? AssigneeId = null,
    WorkItemStatus? Status = null,
    TaskPriority? Priority = null,
    DateOnly? DueBefore = null,
    string? Search = null,
    bool OverdueOnly = false,
    TaskSortField SortBy = TaskSortField.DueDate,
    bool Descending = false);

public sealed record TaskStatusCount(WorkItemStatus Status, int Count);

public sealed record ProjectTaskBoard(
    Guid ProjectId, int Total, int Overdue, int Unassigned, IReadOnlyList<TaskStatusCount> ByStatus);

/// <summary>Task input violates a business rule (400).</summary>
public class InvalidTaskException : PeopleHubDomainException
{
    public InvalidTaskException(string message) : base(message) { }
}

/// <summary>The requested status change or edit is not allowed in the current status (409).</summary>
public sealed class InvalidTaskTransitionException : InvalidStateTransitionException
{
    public InvalidTaskTransitionException(string message) : base(message) { }
}

/// <summary>The supplied version token does not match the task's current version (412 at the API).</summary>
public sealed class TaskVersionMismatchException : PeopleHubDomainException
{
    public TaskVersionMismatchException(Guid taskId)
        : base($"Task '{taskId}' was modified since it was read.")
    {
        TaskId = taskId;
    }

    public Guid TaskId { get; }
}

/// <summary>Concurrent writers kept winning even after retries (409).</summary>
public sealed class TaskConflictException : InvalidStateTransitionException
{
    public TaskConflictException(Guid taskId)
        : base($"Task '{taskId}' was changed concurrently; please retry.")
    {
    }
}
