using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Tasks;

public interface ITaskService
{
    Task<TaskDetails> CreateAsync(CreateTaskCommand command, CancellationToken ct = default);
    Task<TaskDetails> GetAsync(Guid taskId, CancellationToken ct = default);
    Task<TaskDetails> UpdateAsync(Guid taskId, UpdateTaskCommand command, string? expectedVersion, CancellationToken ct = default);
    Task<TaskDetails> AssignAsync(Guid taskId, Guid? assigneeId, string? expectedVersion, Guid? actorId = null, CancellationToken ct = default);
    Task<TaskDetails> ChangeStatusAsync(Guid taskId, WorkItemStatus target, TaskActor actor, string? expectedVersion, CancellationToken ct = default);
    Task<PagedResult<TaskDetails>> SearchAsync(TaskQuery query, int page, int pageSize, CancellationToken ct = default);
    Task<ProjectTaskBoard> GetBoardAsync(Guid projectId, CancellationToken ct = default);
    Task<TaskCommentDetails> AddCommentAsync(Guid taskId, Guid authorId, string body, CancellationToken ct = default);
    Task<PagedResult<TaskCommentDetails>> ListCommentsAsync(Guid taskId, int page, int pageSize, CancellationToken ct = default);
    Task<PagedResult<TaskActivityDetails>> ListActivityAsync(Guid taskId, int page, int pageSize, CancellationToken ct = default);
}

public sealed class TaskService : ITaskService
{
    private const int MaxAttempts = 5;
    private const int MaxTitleLength = 250;
    private const int MaxDescriptionLength = 4000;
    private const int MaxCommentLength = 4000;
    private const int MaxActivityValueLength = 500;

    private static readonly IReadOnlyDictionary<WorkItemStatus, WorkItemStatus[]> AllowedTransitions =
        new Dictionary<WorkItemStatus, WorkItemStatus[]>
        {
            [WorkItemStatus.Todo] = new[] { WorkItemStatus.InProgress, WorkItemStatus.Cancelled },
            [WorkItemStatus.InProgress] = new[] { WorkItemStatus.Blocked, WorkItemStatus.InReview, WorkItemStatus.Done, WorkItemStatus.Cancelled },
            [WorkItemStatus.Blocked] = new[] { WorkItemStatus.InProgress, WorkItemStatus.Cancelled },
            [WorkItemStatus.InReview] = new[] { WorkItemStatus.InProgress, WorkItemStatus.Done, WorkItemStatus.Cancelled },
            [WorkItemStatus.Done] = Array.Empty<WorkItemStatus>(),
            [WorkItemStatus.Cancelled] = Array.Empty<WorkItemStatus>(),
        };

    private readonly PeopleHubDbContext _db;
    private readonly TimeProvider _clock;

    public TaskService(PeopleHubDbContext db, TimeProvider? clock = null)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _clock = clock ?? TimeProvider.System;
    }

    private DateOnly Today => DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);

    public async Task<TaskDetails> CreateAsync(CreateTaskCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        string title = ValidateTitle(command.Title);
        ValidateDescription(command.Description);
        ValidateHours(command.EstimatedHours);
        ValidatePriority(command.Priority);

        _db.ChangeTracker.Clear();
        bool projectExists = await _db.Projects.AsNoTracking().AnyAsync(p => p.Id == command.ProjectId, ct);
        if (!projectExists)
        {
            throw new EntityNotFoundException(nameof(Project), command.ProjectId);
        }
        if (command.AssigneeId is Guid assignee)
        {
            await EnsureCanBeAssignedAsync(command.ProjectId, assignee, ct);
        }

        var task = new ProjectTask
        {
            ProjectId = command.ProjectId,
            Title = title,
            Description = command.Description,
            AssigneeId = command.AssigneeId,
            DueDate = command.DueDate,
            EstimatedHours = command.EstimatedHours,
            Priority = command.Priority,
        };
        _db.Tasks.Add(task);
        AddActivity(task.Id, command.ActorId, "Created", null, title);
        await _db.SaveChangesAsync(ct);
        _db.ChangeTracker.Clear();
        return await GetAsync(task.Id, ct);
    }

    public async Task<TaskDetails> GetAsync(Guid taskId, CancellationToken ct = default)
    {
        _db.ChangeTracker.Clear();
        ProjectTask task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct)
            ?? throw new EntityNotFoundException(nameof(ProjectTask), taskId);
        TaskDetails details = ToDetails(task, FormatVersion(_db.Entry(task).GetVersionToken()), Today);
        _db.ChangeTracker.Clear();
        return details;
    }

    public Task<TaskDetails> UpdateAsync(Guid taskId, UpdateTaskCommand command, string? expectedVersion, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        string? title = command.Title is null ? null : ValidateTitle(command.Title);
        ValidateDescription(command.Description);
        if (command.EstimatedHours is decimal hours) ValidateHours(hours);
        if (command.Priority is TaskPriority priority) ValidatePriority(priority);
        if (command.ProgressPercent is int progress) ValidateProgress(progress);

        return MutateAsync(taskId, expectedVersion, (task, _) =>
        {
            RequireOpen(task, "edited");
            Guid? actor = command.ActorId;
            if (title is not null && title != task.Title)
            {
                AddActivity(task.Id, actor, "TitleChanged", task.Title, title);
                task.Title = title;
            }
            if (command.Description is not null && command.Description != task.Description)
            {
                AddActivity(task.Id, actor, "DescriptionChanged", task.Description, command.Description);
                task.Description = command.Description;
            }
            DateOnly? newDue = command.ClearDueDate ? null : (command.DueDate ?? task.DueDate);
            if (newDue != task.DueDate)
            {
                AddActivity(task.Id, actor, "DueDateChanged", task.DueDate?.ToString("yyyy-MM-dd"), newDue?.ToString("yyyy-MM-dd"));
                task.DueDate = newDue;
            }
            if (command.EstimatedHours is decimal newHours && newHours != task.EstimatedHours)
            {
                AddActivity(task.Id, actor, "EstimateChanged", task.EstimatedHours.ToString("0.##"), newHours.ToString("0.##"));
                task.EstimatedHours = newHours;
            }
            if (command.Priority is TaskPriority newPriority && newPriority != task.Priority)
            {
                AddActivity(task.Id, actor, "PriorityChanged", task.Priority.ToString(), newPriority.ToString());
                task.Priority = newPriority;
            }
            if (command.ProgressPercent is int newProgress && newProgress != task.ProgressPercent)
            {
                AddActivity(task.Id, actor, "ProgressChanged", task.ProgressPercent.ToString(), newProgress.ToString());
                task.ProgressPercent = newProgress;
            }
            return Task.CompletedTask;
        }, ct);
    }

    public Task<TaskDetails> AssignAsync(Guid taskId, Guid? assigneeId, string? expectedVersion, Guid? actorId = null, CancellationToken ct = default)
    {
        return MutateAsync(taskId, expectedVersion, async (task, token) =>
        {
            RequireOpen(task, "reassigned");
            if (assigneeId is Guid newAssignee)
            {
                await EnsureCanBeAssignedAsync(task.ProjectId, newAssignee, token);
            }
            else if (task.Status != WorkItemStatus.Todo)
            {
                throw new InvalidTaskTransitionException(
                    $"Task '{task.Id}' is {task.Status} and must keep an assignee; unassign is only allowed while {WorkItemStatus.Todo}.");
            }
            if (assigneeId != task.AssigneeId)
            {
                AddActivity(task.Id, actorId, "Reassigned", task.AssigneeId?.ToString(), assigneeId?.ToString());
                task.AssigneeId = assigneeId;
            }
        }, ct);
    }

    public Task<TaskDetails> ChangeStatusAsync(
        Guid taskId, WorkItemStatus target, TaskActor actor, string? expectedVersion, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (!Enum.IsDefined(target))
        {
            throw new InvalidTaskException($"Status '{target}' is not a valid task status.");
        }

        return MutateAsync(taskId, expectedVersion, async (task, token) =>
        {
            await EnsureActorMayChangeStatusAsync(task, actor, token);
            if (!AllowedTransitions[task.Status].Contains(target))
            {
                string allowed = AllowedTransitions[task.Status].Length == 0
                    ? "none (the task is final)"
                    : string.Join(", ", AllowedTransitions[task.Status]);
                throw new InvalidTaskTransitionException(
                    $"Task '{task.Id}' cannot move from {task.Status} to {target}. Allowed: {allowed}.");
            }
            if (task.AssigneeId is null && target != WorkItemStatus.Cancelled)
            {
                throw new InvalidTaskTransitionException($"Task '{task.Id}' needs an assignee before it can move to {target}.");
            }

            AddActivity(task.Id, actor.EmployeeId, "StatusChanged", task.Status.ToString(), target.ToString());
            task.Status = target;
            if (target == WorkItemStatus.Done && task.ProgressPercent != 100)
            {
                AddActivity(task.Id, actor.EmployeeId, "ProgressChanged", task.ProgressPercent.ToString(), "100");
                task.ProgressPercent = 100;
            }
        }, ct);
    }

    public async Task<TaskCommentDetails> AddCommentAsync(Guid taskId, Guid authorId, string body, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new InvalidTaskException("Comment body is required.");
        }
        string trimmed = body.Trim();
        if (trimmed.Length > MaxCommentLength)
        {
            throw new InvalidTaskException($"Comment must be at most {MaxCommentLength} characters.");
        }

        _db.ChangeTracker.Clear();
        if (!await _db.Tasks.AsNoTracking().AnyAsync(t => t.Id == taskId, ct))
        {
            throw new EntityNotFoundException(nameof(ProjectTask), taskId);
        }
        await EmployeeGuard.EnsureActiveAsync(_db, authorId, ct);

        var comment = new ProjectTaskComment { TaskId = taskId, AuthorId = authorId, Body = trimmed };
        _db.TaskComments.Add(comment);
        AddActivity(taskId, authorId, "CommentAdded", null, Truncate(trimmed));
        await _db.SaveChangesAsync(ct);
        _db.ChangeTracker.Clear();
        return new TaskCommentDetails(comment.Id, comment.TaskId, comment.AuthorId, comment.Body, comment.CreatedAt);
    }

    public async Task<PagedResult<TaskCommentDetails>> ListCommentsAsync(Guid taskId, int page, int pageSize, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        _db.ChangeTracker.Clear();
        await RequireTaskExistsAsync(taskId, ct);
        IQueryable<ProjectTaskComment> query = _db.TaskComments.AsNoTracking().Where(c => c.TaskId == taskId);
        int total = await query.CountAsync(ct);
        List<ProjectTaskComment> rows = await query.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<TaskCommentDetails>(
            rows.Select(c => new TaskCommentDetails(c.Id, c.TaskId, c.AuthorId, c.Body, c.CreatedAt)).ToList(), page, pageSize, total);
    }

    public async Task<PagedResult<TaskActivityDetails>> ListActivityAsync(Guid taskId, int page, int pageSize, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        _db.ChangeTracker.Clear();
        await RequireTaskExistsAsync(taskId, ct);
        IQueryable<ProjectTaskActivity> query = _db.TaskActivities.AsNoTracking().Where(a => a.TaskId == taskId);
        int total = await query.CountAsync(ct);
        List<ProjectTaskActivity> rows = await query.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<TaskActivityDetails>(
            rows.Select(a => new TaskActivityDetails(a.Id, a.TaskId, a.ActorId, a.Action, a.OldValue, a.NewValue, a.CreatedAt)).ToList(),
            page, pageSize, total);
    }

    public async Task<PagedResult<TaskDetails>> SearchAsync(TaskQuery query, int page, int pageSize, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        Paging.Validate(page, pageSize);
        DateOnly today = Today;
        _db.ChangeTracker.Clear();

        IQueryable<ProjectTask> tasks = _db.Tasks.AsNoTracking();
        if (query.ProjectId is Guid projectId) tasks = tasks.Where(t => t.ProjectId == projectId);
        if (query.AssigneeId is Guid assigneeId) tasks = tasks.Where(t => t.AssigneeId == assigneeId);
        if (query.Status is WorkItemStatus status) tasks = tasks.Where(t => t.Status == status);
        if (query.Priority is TaskPriority priority) tasks = tasks.Where(t => t.Priority == priority);
        if (query.DueBefore is DateOnly dueBefore) tasks = tasks.Where(t => t.DueDate != null && t.DueDate < dueBefore);
        if (query.OverdueOnly)
        {
            tasks = tasks.Where(t => t.DueDate != null && t.DueDate < today
                && t.Status != WorkItemStatus.Done && t.Status != WorkItemStatus.Cancelled);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string term = query.Search.Trim().ToLower();
            tasks = tasks.Where(t => t.Title.ToLower().Contains(term)
                || (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        int total = await tasks.CountAsync(ct);
        List<Guid> pageIds = await ApplyOrder(tasks, query.SortBy, query.Descending)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(t => t.Id).ToListAsync(ct);

        // Tracked read so the version token (a shadow property on SQL Server) is available; order is restored from pageIds.
        List<ProjectTask> rows = await _db.Tasks.AsTracking().Where(t => pageIds.Contains(t.Id)).ToListAsync(ct);
        Dictionary<Guid, TaskDetails> byId = rows.ToDictionary(
            t => t.Id, t => ToDetails(t, FormatVersion(_db.Entry(t).GetVersionToken()), today));
        _db.ChangeTracker.Clear();
        return new PagedResult<TaskDetails>(
            pageIds.Where(byId.ContainsKey).Select(id => byId[id]).ToList(), page, pageSize, total);
    }

    public async Task<ProjectTaskBoard> GetBoardAsync(Guid projectId, CancellationToken ct = default)
    {
        _db.ChangeTracker.Clear();
        if (!await _db.Projects.AsNoTracking().AnyAsync(p => p.Id == projectId, ct))
        {
            throw new EntityNotFoundException(nameof(Project), projectId);
        }

        DateOnly today = Today;
        Dictionary<WorkItemStatus, int> counts = await _db.Tasks.AsNoTracking()
            .Where(t => t.ProjectId == projectId)
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);
        int overdue = await _db.Tasks.AsNoTracking().CountAsync(
            t => t.ProjectId == projectId && t.DueDate != null && t.DueDate < today
                && t.Status != WorkItemStatus.Done && t.Status != WorkItemStatus.Cancelled, ct);
        int unassigned = await _db.Tasks.AsNoTracking().CountAsync(t => t.ProjectId == projectId && t.AssigneeId == null, ct);

        List<TaskStatusCount> byStatus = Enum.GetValues<WorkItemStatus>()
            .Select(s => new TaskStatusCount(s, counts.GetValueOrDefault(s)))
            .ToList();
        return new ProjectTaskBoard(projectId, byStatus.Sum(c => c.Count), overdue, unassigned, byStatus);
    }

    /// <summary>
    /// Loads the task tracked, applies the change and saves it with the activity rows in one SaveChanges.
    /// The Version token guards the UPDATE: with an expected version a lost race is a version mismatch;
    /// without one the change is re-read, re-validated and retried.
    /// </summary>
    private async Task<TaskDetails> MutateAsync(
        Guid taskId, string? expectedVersion, Func<ProjectTask, CancellationToken, Task> apply, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            _db.ChangeTracker.Clear();
            ProjectTask task = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct)
                ?? throw new EntityNotFoundException(nameof(ProjectTask), taskId);
            string currentVersion = FormatVersion(_db.Entry(task).GetVersionToken());
            if (expectedVersion is not null && expectedVersion != currentVersion)
            {
                throw new TaskVersionMismatchException(taskId);
            }

            await apply(task, ct);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                if (expectedVersion is not null)
                {
                    throw new TaskVersionMismatchException(taskId);
                }
                continue;
            }
            return await GetAsync(taskId, ct);
        }
        _db.ChangeTracker.Clear();
        throw new TaskConflictException(taskId);
    }

    private async Task RequireTaskExistsAsync(Guid taskId, CancellationToken ct)
    {
        if (!await _db.Tasks.AsNoTracking().AnyAsync(t => t.Id == taskId, ct))
        {
            throw new EntityNotFoundException(nameof(ProjectTask), taskId);
        }
    }

    private void AddActivity(Guid taskId, Guid? actorId, string action, string? oldValue, string? newValue) =>
        _db.TaskActivities.Add(new ProjectTaskActivity
        {
            TaskId = taskId,
            ActorId = actorId,
            Action = action,
            OldValue = oldValue is null ? null : Truncate(oldValue),
            NewValue = newValue is null ? null : Truncate(newValue),
        });

    private static string Truncate(string value) =>
        value.Length <= MaxActivityValueLength ? value : value[..MaxActivityValueLength];

    /// <summary>Opaque version string: uint on Postgres, base64 rowversion on SQL Server.</summary>
    private static string FormatVersion(object? token) => token switch
    {
        uint version => version.ToString(System.Globalization.CultureInfo.InvariantCulture),
        byte[] rowVersion => Convert.ToBase64String(rowVersion),
        _ => throw new InvalidOperationException("Task has no readable concurrency token."),
    };

    private async Task EnsureCanBeAssignedAsync(Guid projectId, Guid employeeId, CancellationToken ct)
    {
        await EmployeeGuard.EnsureActiveAsync(_db, employeeId, ct);

        DateOnly today = Today;
        bool isMember = await _db.ProjectAssignments.AsNoTracking().AnyAsync(a =>
            a.ProjectId == projectId && a.EmployeeId == employeeId
            && a.StartDate <= today && (a.EndDate == null || a.EndDate >= today), ct);
        if (!isMember)
        {
            throw new ProjectAssignmentRequiredException(employeeId, projectId, today);
        }
    }

    private async Task EnsureActorMayChangeStatusAsync(ProjectTask task, TaskActor actor, CancellationToken ct)
    {
        if (actor.IsManagerOrAbove)
        {
            return;
        }
        if (actor.EmployeeId is not Guid actorId)
        {
            throw new UnauthorizedAccessException("The acting employee is required to change a task's status.");
        }
        if (task.AssigneeId == actorId)
        {
            return;
        }

        bool isProjectManager = await _db.Projects.AsNoTracking().AnyAsync(p => p.Id == task.ProjectId && p.ManagerId == actorId, ct);
        bool isAssigneeManager = task.AssigneeId is Guid assignee
            && await _db.Employees.AsNoTracking().AnyAsync(e => e.Id == assignee && e.ManagerId == actorId, ct);
        if (!isProjectManager && !isAssigneeManager)
        {
            throw new UnauthorizedAccessException("Only the assignee or a manager can change a task's status.");
        }
    }

    private static void RequireOpen(ProjectTask task, string verb)
    {
        if (task.Status is WorkItemStatus.Done or WorkItemStatus.Cancelled)
        {
            throw new InvalidTaskTransitionException($"Task '{task.Id}' is {task.Status} and cannot be {verb}.");
        }
    }

    private static IOrderedQueryable<ProjectTask> ApplyOrder(IQueryable<ProjectTask> tasks, TaskSortField field, bool descending)
    {
        // Tasks without a due date sort last when ascending; Id is the tie-breaker so pages are stable.
        return field switch
        {
            TaskSortField.Priority => descending
                ? tasks.OrderByDescending(t => (t.Priority == TaskPriority.Critical ? 3 : t.Priority == TaskPriority.High ? 2 : t.Priority == TaskPriority.Medium ? 1 : 0)).ThenBy(t => t.Id)
                : tasks.OrderBy(t => (t.Priority == TaskPriority.Critical ? 3 : t.Priority == TaskPriority.High ? 2 : t.Priority == TaskPriority.Medium ? 1 : 0)).ThenBy(t => t.Id),
            TaskSortField.Title => descending ? tasks.OrderByDescending(t => t.Title).ThenBy(t => t.Id) : tasks.OrderBy(t => t.Title).ThenBy(t => t.Id),
            TaskSortField.Status => descending ? tasks.OrderByDescending(t => t.Status).ThenBy(t => t.Id) : tasks.OrderBy(t => t.Status).ThenBy(t => t.Id),
            TaskSortField.CreatedAt => descending ? tasks.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id) : tasks.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id),
            TaskSortField.UpdatedAt => descending ? tasks.OrderByDescending(t => t.UpdatedAt).ThenBy(t => t.Id) : tasks.OrderBy(t => t.UpdatedAt).ThenBy(t => t.Id),
            _ => descending
                ? tasks.OrderByDescending(t => t.DueDate != null).ThenByDescending(t => t.DueDate).ThenBy(t => t.Id)
                : tasks.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate).ThenBy(t => t.Id),
        };
    }

    private static void ValidatePriority(TaskPriority priority)
    {
        if (!Enum.IsDefined(priority))
        {
            throw new InvalidTaskException($"Priority '{priority}' is not a valid task priority.");
        }
    }

    private static void ValidateProgress(int progress)
    {
        if (progress < 0 || progress > 100)
        {
            throw new InvalidTaskException("Progress percent must be between 0 and 100.");
        }
    }

    private static string ValidateTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new InvalidTaskException("Task title is required.");
        }
        string trimmed = title.Trim();
        if (trimmed.Length > MaxTitleLength)
        {
            throw new InvalidTaskException($"Task title must be at most {MaxTitleLength} characters.");
        }
        return trimmed;
    }

    private static void ValidateDescription(string? description)
    {
        if (description is not null && description.Length > MaxDescriptionLength)
        {
            throw new InvalidTaskException($"Task description must be at most {MaxDescriptionLength} characters.");
        }
    }

    private static void ValidateHours(decimal hours)
    {
        if (hours < 0 || hours > 9999m)
        {
            throw new InvalidTaskException("Estimated hours must be between 0 and 9999.");
        }
    }

    private static TaskDetails ToDetails(ProjectTask t, string version, DateOnly today) => new(
        t.Id, t.ProjectId, t.Title, t.Description, t.AssigneeId, t.Status, t.DueDate, t.EstimatedHours,
        t.DueDate is DateOnly due && due < today && t.Status is not (WorkItemStatus.Done or WorkItemStatus.Cancelled),
        t.CreatedAt, t.UpdatedAt, t.Priority, t.ProgressPercent, version);
}

public static class TasksModule
{
    public static IServiceCollection AddTasksModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<ITaskService>(sp => new TaskService(sp.GetRequiredService<PeopleHubDbContext>()));
        return services;
    }
}
