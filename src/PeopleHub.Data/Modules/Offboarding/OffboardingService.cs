using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Offboarding;

public interface IOffboardingService
{
    Task<IReadOnlyList<OffboardingChecklistView>> ListChecklistsAsync(Guid employeeId, CancellationToken ct = default);
    Task<OffboardingTaskView> CompleteTaskAsync(Guid taskId, CancellationToken ct = default);
    Task<OffboardingTaskView> SkipTaskAsync(Guid taskId, CancellationToken ct = default);
}

public sealed class OffboardingService : IOffboardingService
{
    private readonly PeopleHubDbContext _db;
    private readonly TimeProvider _time;

    public OffboardingService(PeopleHubDbContext db, TimeProvider? timeProvider = null)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _time = timeProvider ?? TimeProvider.System;
    }

    private DateOnly Today => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

    // Title, description, days after the termination date (negative = before).
    private static readonly (string Title, string Description, int DueOffsetDays)[] DefaultTasks =
    {
        ("Return company assets", "Collect laptop, badge and any other assigned equipment.", 0),
        ("Revoke system access", "Disable email, SSO and application accounts.", 0),
        ("Knowledge transfer", "Hand off open work and documentation to the team.", -3),
        ("Conduct exit interview", "Gather feedback on the employee's experience.", -1),
        ("Final pay and benefits settlement", "Process the final payslip and benefit terminations.", 7),
    };

    /// <summary>Builds the default checklist for a departing employee; the caller adds the rows to the context.</summary>
    public static (OffboardingChecklist Checklist, List<OffboardingTask> Tasks) BuildDefaultChecklist(
        Guid employeeId, DateOnly terminationDate, Guid? assigneeId)
    {
        var checklist = new OffboardingChecklist { EmployeeId = employeeId, Title = "Employee offboarding" };
        List<OffboardingTask> tasks = DefaultTasks.Select(t => new OffboardingTask
        {
            ChecklistId = checklist.Id,
            Title = t.Title,
            Description = t.Description,
            AssigneeId = assigneeId,
            DueDate = terminationDate.AddDays(t.DueOffsetDays),
            Status = OnboardingTaskStatus.Pending,
        }).ToList();
        return (checklist, tasks);
    }

    public async Task<IReadOnlyList<OffboardingChecklistView>> ListChecklistsAsync(Guid employeeId, CancellationToken ct = default)
    {
        if (!await _db.Employees.AsNoTracking().AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new EntityNotFoundException(nameof(Employee), employeeId);
        }
        DateOnly today = Today;
        var checklists = await _db.OffboardingChecklists.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId)
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .ToListAsync(ct);
        if (checklists.Count == 0)
        {
            return Array.Empty<OffboardingChecklistView>();
        }

        List<Guid> ids = checklists.Select(c => c.Id).ToList();
        List<OffboardingTask> tasks = await _db.OffboardingTasks.AsNoTracking()
            .Where(t => ids.Contains(t.ChecklistId))
            .OrderBy(t => t.DueDate).ThenBy(t => t.Title)
            .ToListAsync(ct);
        return checklists.Select(c => new OffboardingChecklistView(
            c.Id, c.EmployeeId, c.Title,
            tasks.Where(t => t.ChecklistId == c.Id).Select(t => ToView(t, c.EmployeeId, today)).ToList())).ToList();
    }

    public Task<OffboardingTaskView> CompleteTaskAsync(Guid taskId, CancellationToken ct = default) =>
        ChangeAsync(taskId, OnboardingTaskStatus.Completed, ct);

    public Task<OffboardingTaskView> SkipTaskAsync(Guid taskId, CancellationToken ct = default) =>
        ChangeAsync(taskId, OnboardingTaskStatus.Skipped, ct);

    private async Task<OffboardingTaskView> ChangeAsync(Guid taskId, OnboardingTaskStatus target, CancellationToken ct)
    {
        OffboardingTask task = await _db.OffboardingTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct)
            ?? throw new EntityNotFoundException(nameof(OffboardingTask), taskId);
        if (task.Status != OnboardingTaskStatus.Pending)
        {
            throw new InvalidStateTransitionException($"Offboarding task '{taskId}' is {task.Status}; only a Pending task can become {target}.");
        }
        task.Status = target;
        task.CompletedAt = target == OnboardingTaskStatus.Completed ? _time.GetUtcNow() : null;
        await _db.SaveChangesAsync(ct);

        Guid employeeId = await _db.OffboardingChecklists.AsNoTracking()
            .Where(c => c.Id == task.ChecklistId).Select(c => c.EmployeeId).SingleAsync(ct);
        return ToView(task, employeeId, Today);
    }

    private static OffboardingTaskView ToView(OffboardingTask t, Guid employeeId, DateOnly today) =>
        new(t.Id, t.ChecklistId, employeeId, t.Title, t.Description, t.AssigneeId, t.DueDate, t.Status, t.CompletedAt,
            t.Status == OnboardingTaskStatus.Pending && t.DueDate is DateOnly due && due < today);
}
