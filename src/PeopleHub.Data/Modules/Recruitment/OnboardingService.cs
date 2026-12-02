using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

public interface IOnboardingService
{
    /// <summary>Checklists (with tasks) of one employee, newest first.</summary>
    Task<IReadOnlyList<OnboardingChecklistView>> ListChecklistsAsync(Guid employeeId, CancellationToken ct = default);

    Task<PagedResult<OnboardingTaskView>> ListTasksAsync(OnboardingTaskFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default);

    /// <summary>Pending to Completed; stamps CompletedAt.</summary>
    Task<OnboardingTaskView> CompleteTaskAsync(Guid taskId, CancellationToken ct = default);

    /// <summary>Pending to Skipped.</summary>
    Task<OnboardingTaskView> SkipTaskAsync(Guid taskId, CancellationToken ct = default);
}

public sealed class OnboardingService : IOnboardingService
{
    private readonly PeopleHubDbContext _db;
    private readonly TimeProvider _time;

    public OnboardingService(PeopleHubDbContext db, TimeProvider? timeProvider = null)
    {
        _db = db;
        _time = timeProvider ?? TimeProvider.System;
    }

    private DateOnly Today => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

    // Title, description, days after the hire date.
    private static readonly (string Title, string Description, int DueOffsetDays)[] DefaultTasks =
    {
        ("Complete HR paperwork", "Sign the employment contract and tax forms.", 0),
        ("Submit identification documents", "Provide identity and work-eligibility documents.", 0),
        ("Set up workstation and accounts", "Provision laptop, email and system access.", 0),
        ("Meet the team and manager", "Introductions and a first-week plan.", 7),
        ("Complete compliance training", "Finish the mandatory security and conduct training.", 30),
    };

    /// <summary>Builds the default checklist for a new hire; the caller adds the rows to the context.</summary>
    internal static (OnboardingChecklist Checklist, List<OnboardingTask> Tasks) BuildDefaultChecklist(
        Guid employeeId, Guid? jobApplicationId, DateOnly hireDate, Guid? assigneeId)
    {
        var checklist = new OnboardingChecklist { EmployeeId = employeeId, JobApplicationId = jobApplicationId, Title = "New hire onboarding" };
        List<OnboardingTask> tasks = DefaultTasks.Select(t => new OnboardingTask
        {
            ChecklistId = checklist.Id,
            Title = t.Title,
            Description = t.Description,
            AssigneeId = assigneeId,
            DueDate = hireDate.AddDays(t.DueOffsetDays),
            Status = OnboardingTaskStatus.Pending,
        }).ToList();
        return (checklist, tasks);
    }

    public async Task<IReadOnlyList<OnboardingChecklistView>> ListChecklistsAsync(Guid employeeId, CancellationToken ct = default)
    {
        if (!await _db.Employees.AsNoTracking().AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
        DateOnly today = Today;
        var checklists = await _db.OnboardingChecklists.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId)
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .ToListAsync(ct);
        if (checklists.Count == 0)
        {
            return Array.Empty<OnboardingChecklistView>();
        }

        List<Guid> ids = checklists.Select(c => c.Id).ToList();
        List<OnboardingTask> tasks = await _db.OnboardingTasks.AsNoTracking()
            .Where(t => ids.Contains(t.ChecklistId))
            .OrderBy(t => t.DueDate).ThenBy(t => t.Title)
            .ToListAsync(ct);
        return checklists.Select(c => new OnboardingChecklistView(
            c.Id, c.EmployeeId, c.JobApplicationId, c.Title,
            tasks.Where(t => t.ChecklistId == c.Id).Select(t => ToView(t, c.EmployeeId, today)).ToList())).ToList();
    }

    public async Task<PagedResult<OnboardingTaskView>> ListTasksAsync(
        OnboardingTaskFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        DateOnly today = Today;
        var query =
            from t in _db.OnboardingTasks.AsNoTracking()
            join c in _db.OnboardingChecklists.AsNoTracking() on t.ChecklistId equals c.Id
            select new { Task = t, c.EmployeeId };
        if (filter.EmployeeId is Guid employee) query = query.Where(x => x.EmployeeId == employee);
        if (filter.AssigneeId is Guid assignee) query = query.Where(x => x.Task.AssigneeId == assignee);
        if (filter.Status is OnboardingTaskStatus status) query = query.Where(x => x.Task.Status == status);
        if (filter.OverdueOnly)
        {
            query = query.Where(x => x.Task.Status == OnboardingTaskStatus.Pending && x.Task.DueDate != null && x.Task.DueDate < today);
        }

        int total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(x => x.Task.DueDate == null).ThenBy(x => x.Task.DueDate).ThenBy(x => x.Task.Title).ThenBy(x => x.Task.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<OnboardingTaskView>(rows.Select(r => ToView(r.Task, r.EmployeeId, today)).ToList(), page, pageSize, total);
    }

    public Task<OnboardingTaskView> CompleteTaskAsync(Guid taskId, CancellationToken ct = default) =>
        ChangeAsync(taskId, OnboardingTaskStatus.Completed, ct);

    public Task<OnboardingTaskView> SkipTaskAsync(Guid taskId, CancellationToken ct = default) =>
        ChangeAsync(taskId, OnboardingTaskStatus.Skipped, ct);

    private async Task<OnboardingTaskView> ChangeAsync(Guid taskId, OnboardingTaskStatus target, CancellationToken ct)
    {
        OnboardingTask task = await _db.OnboardingTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct)
            ?? throw new EntityNotFoundException(nameof(OnboardingTask), taskId);
        if (task.Status != OnboardingTaskStatus.Pending)
        {
            throw new InvalidStateTransitionException($"Onboarding task '{taskId}' is {task.Status}; only a Pending task can become {target}.");
        }
        task.Status = target;
        task.CompletedAt = target == OnboardingTaskStatus.Completed ? _time.GetUtcNow() : null;
        await _db.SaveChangesAsync(ct);

        Guid employeeId = await _db.OnboardingChecklists.AsNoTracking()
            .Where(c => c.Id == task.ChecklistId).Select(c => c.EmployeeId).SingleAsync(ct);
        return ToView(task, employeeId, Today);
    }

    private static OnboardingTaskView ToView(OnboardingTask t, Guid employeeId, DateOnly today) =>
        new(t.Id, t.ChecklistId, employeeId, t.Title, t.Description, t.AssigneeId, t.DueDate, t.Status, t.CompletedAt,
            t.Status == OnboardingTaskStatus.Pending && t.DueDate is DateOnly due && due < today);
}
