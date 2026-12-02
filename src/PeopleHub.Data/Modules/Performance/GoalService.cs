using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Performance;

public interface IGoalService
{
    /// <summary>Creates a goal for the employee. Allowed for the employee, their manager, and HR/Admin.</summary>
    Task<GoalDto> CreateAsync(PerformanceActor actor, Guid employeeId, string title, string? description, DateOnly? dueDate,
        CancellationToken cancellationToken = default);

    /// <summary>When expectedVersion is given and no longer current, fails with a 409 instead of overwriting.</summary>
    Task<GoalDto> UpdateAsync(PerformanceActor actor, Guid goalId, string title, string? description, DateOnly? dueDate,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    /// <summary>Sets progress (0-100). A NotStarted goal with progress above 0 becomes InProgress; completion is explicit.</summary>
    Task<GoalDto> UpdateProgressAsync(PerformanceActor actor, Guid goalId, decimal progressPercent,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    /// <summary>NotStarted to InProgress/Cancelled, InProgress to Completed/Cancelled. Completing sets progress to 100.</summary>
    Task<GoalDto> SetStatusAsync(PerformanceActor actor, Guid goalId, GoalStatus status,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    Task DeleteAsync(PerformanceActor actor, Guid goalId, CancellationToken cancellationToken = default);

    Task<GoalDto> GetAsync(PerformanceActor actor, Guid goalId, CancellationToken cancellationToken = default);

    Task<PagedResult<GoalDto>> ListForEmployeeAsync(PerformanceActor actor, Guid employeeId, GoalStatus? status, int page, int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Goals of the actor's direct reports (all employees for HR/Admin).</summary>
    Task<PagedResult<GoalDto>> ListTeamAsync(PerformanceActor actor, GoalStatus? status, int page, int pageSize,
        CancellationToken cancellationToken = default);
}

public sealed class GoalService : IGoalService
{
    private const int MaxTitleLength = 250;
    private const int MaxDescriptionLength = 4000;

    private readonly PeopleHubDbContext _db;

    public GoalService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public Task<GoalDto> CreateAsync(PerformanceActor actor, Guid employeeId, string title, string? description, DateOnly? dueDate,
        CancellationToken cancellationToken = default)
    {
        string cleanTitle = ValidateText(title, description);
        return TransactionRunner.ExecuteAsync(_db, nameof(CreateAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, employeeId, ct);
            if (!relation.CanView)
            {
                throw new PerformanceAccessDeniedException(actor.EmployeeId, $"create goals for employee '{employeeId}'");
            }
            await EmployeeGuard.EnsureActiveAsync(_db, employeeId, ct);

            var goal = new Goal { EmployeeId = employeeId, Title = cleanTitle, Description = description, DueDate = dueDate };
            _db.Goals.Add(goal);
            await _db.SaveChangesAsync(ct);
            return ToDto(goal);
        }, cancellationToken);
    }

    public Task<GoalDto> UpdateAsync(PerformanceActor actor, Guid goalId, string title, string? description, DateOnly? dueDate,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        string cleanTitle = ValidateText(title, description);
        return MutateAsync(nameof(UpdateAsync), actor, goalId, goal =>
        {
            EnsureOpen(goal);
            goal.Title = cleanTitle;
            goal.Description = description;
            goal.DueDate = dueDate;
        }, expectedVersion, cancellationToken);
    }

    public Task<GoalDto> UpdateProgressAsync(PerformanceActor actor, Guid goalId, decimal progressPercent,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        if (progressPercent < 0m || progressPercent > 100m)
        {
            throw new InvalidPerformanceException($"Progress must be between 0 and 100; got {progressPercent}.");
        }
        if (decimal.Round(progressPercent, 2) != progressPercent)
        {
            throw new InvalidPerformanceException($"Progress may have at most 2 decimal places; got {progressPercent}.");
        }

        return MutateAsync(nameof(UpdateProgressAsync), actor, goalId, goal =>
        {
            EnsureOpen(goal);
            goal.ProgressPercent = progressPercent;
            if (progressPercent > 0m && goal.Status == GoalStatus.NotStarted)
            {
                goal.Status = GoalStatus.InProgress;
            }
        }, expectedVersion, cancellationToken);
    }

    public Task<GoalDto> SetStatusAsync(PerformanceActor actor, Guid goalId, GoalStatus status,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        return MutateAsync(nameof(SetStatusAsync), actor, goalId, goal =>
        {
            if (goal.Status == status)
            {
                return;
            }
            bool allowed = (goal.Status, status) switch
            {
                (GoalStatus.NotStarted, GoalStatus.InProgress) => true,
                (GoalStatus.NotStarted, GoalStatus.Cancelled) => true,
                (GoalStatus.InProgress, GoalStatus.Completed) => true,
                (GoalStatus.InProgress, GoalStatus.Cancelled) => true,
                _ => false,
            };
            if (!allowed)
            {
                throw new InvalidStateTransitionException($"Goal '{goal.Id}' cannot change from {goal.Status} to {status}.");
            }
            goal.Status = status;
            if (status == GoalStatus.Completed)
            {
                goal.ProgressPercent = 100m;
            }
        }, expectedVersion, cancellationToken);
    }

    public Task DeleteAsync(PerformanceActor actor, Guid goalId, CancellationToken cancellationToken = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(DeleteAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            Goal goal = await LoadAuthorizedAsync(actor, goalId, "delete this goal", ct);
            if (goal.ReviewId is Guid reviewId
                && await _db.PerformanceReviews.AnyAsync(r => r.Id == reviewId && r.Status != ReviewStatus.Draft, ct))
            {
                throw new InvalidStateTransitionException($"Goal '{goalId}' belongs to a finalized review and cannot be deleted.");
            }
            _db.Goals.Remove(goal);
            await _db.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);
    }

    public async Task<GoalDto> GetAsync(PerformanceActor actor, Guid goalId, CancellationToken cancellationToken = default)
    {
        Goal goal = await _db.Goals.FirstOrDefaultAsync(g => g.Id == goalId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(Goal), goalId);
        PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, goal.EmployeeId, cancellationToken);
        if (!relation.CanView)
        {
            throw new PerformanceAccessDeniedException(actor.EmployeeId, $"view goal '{goalId}'");
        }
        return ToDto(goal);
    }

    public async Task<PagedResult<GoalDto>> ListForEmployeeAsync(PerformanceActor actor, Guid employeeId, GoalStatus? status, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, employeeId, cancellationToken);
        if (!relation.CanView)
        {
            throw new PerformanceAccessDeniedException(actor.EmployeeId, $"view goals of employee '{employeeId}'");
        }
        return await PageAsync(_db.Goals.Where(g => g.EmployeeId == employeeId), status, page, pageSize, cancellationToken);
    }

    public async Task<PagedResult<GoalDto>> ListTeamAsync(PerformanceActor actor, GoalStatus? status, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        await EmployeeGuard.EnsureActiveAsync(_db, actor.EmployeeId, cancellationToken);
        IQueryable<Guid> team = PerformanceAccess.TeamMemberIds(_db, actor);
        return await PageAsync(_db.Goals.Where(g => team.Contains(g.EmployeeId)), status, page, pageSize, cancellationToken);
    }

    private async Task<PagedResult<GoalDto>> PageAsync(IQueryable<Goal> query, GoalStatus? status, int page, int pageSize, CancellationToken ct)
    {
        if (status is GoalStatus goalStatus)
        {
            query = query.Where(g => g.Status == goalStatus);
        }
        int total = await query.CountAsync(ct);
        List<Goal> rows = await query
            .OrderBy(g => g.DueDate == null).ThenBy(g => g.DueDate).ThenBy(g => g.CreatedAt).ThenBy(g => g.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<GoalDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    private Task<GoalDto> MutateAsync(string operation, PerformanceActor actor, Guid goalId, Action<Goal> apply, string? expectedVersion, CancellationToken cancellationToken)
    {
        // The row version makes a lost update fail the save; the runner then reloads and re-applies the change.
        return TransactionRunner.ExecuteAsync(_db, operation, IsolationLevel.ReadCommitted, async ct =>
        {
            Goal goal = await LoadAuthorizedAsync(actor, goalId, "change this goal", ct);
            ModuleVersion.EnsureMatches(_db.Entry(goal), expectedVersion, nameof(Goal), goalId);
            apply(goal);
            goal.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return ToDto(goal);
        }, cancellationToken);
    }

    private async Task<Goal> LoadAuthorizedAsync(PerformanceActor actor, Guid goalId, string action, CancellationToken ct)
    {
        Goal goal = await _db.Goals.FirstOrDefaultAsync(g => g.Id == goalId, ct)
            ?? throw new EntityNotFoundException(nameof(Goal), goalId);
        PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, goal.EmployeeId, ct);
        if (!relation.CanView)
        {
            throw new PerformanceAccessDeniedException(actor.EmployeeId, action);
        }
        return goal;
    }

    private static void EnsureOpen(Goal goal)
    {
        if (goal.Status is GoalStatus.Completed or GoalStatus.Cancelled)
        {
            throw new InvalidStateTransitionException($"Goal '{goal.Id}' is {goal.Status} and can no longer be changed.");
        }
    }

    private static string ValidateText(string title, string? description)
    {
        string cleanTitle = (title ?? string.Empty).Trim();
        if (cleanTitle.Length == 0 || cleanTitle.Length > MaxTitleLength)
        {
            throw new InvalidPerformanceException($"Goal title is required and may be at most {MaxTitleLength} characters.");
        }
        if (description is not null && description.Length > MaxDescriptionLength)
        {
            throw new InvalidPerformanceException($"Goal description may be at most {MaxDescriptionLength} characters; got {description.Length}.");
        }
        return cleanTitle;
    }

    private GoalDto ToDto(Goal g) =>
        new(g.Id, g.EmployeeId, g.ReviewId, g.Title, g.Description, g.DueDate, g.ProgressPercent, g.Status, g.CreatedAt, g.UpdatedAt,
            ModuleVersion.Format(_db.Entry(g)));
}
