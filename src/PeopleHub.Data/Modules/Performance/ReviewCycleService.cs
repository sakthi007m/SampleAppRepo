using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Performance;

public interface IReviewCycleService
{
    /// <summary>HR/Admin only.</summary>
    Task<ReviewCycleDto> CreateAsync(PerformanceActor actor, ReviewCycleInput input, CancellationToken cancellationToken = default);

    /// <summary>HR/Admin only. A stale expectedVersion fails with 409.</summary>
    Task<ReviewCycleDto> UpdateAsync(PerformanceActor actor, Guid cycleId, ReviewCycleInput input,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    /// <summary>HR/Admin only. A cycle that already has reviews cannot be deleted.</summary>
    Task DeleteAsync(PerformanceActor actor, Guid cycleId, CancellationToken cancellationToken = default);

    Task<ReviewCycleDto> GetAsync(Guid cycleId, CancellationToken cancellationToken = default);

    /// <summary>Cycles, newest period first.</summary>
    Task<PagedResult<ReviewCycleDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}

public sealed class ReviewCycleService : IReviewCycleService
{
    private readonly PeopleHubDbContext _db;

    public ReviewCycleService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public Task<ReviewCycleDto> CreateAsync(PerformanceActor actor, ReviewCycleInput input, CancellationToken cancellationToken = default)
    {
        EnsurePrivileged(actor, "create review cycles");
        ReviewCycleInput clean = Validate(input);
        return TransactionRunner.ExecuteAsync(_db, nameof(CreateAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            await EnsureNameFreeAsync(clean.Name, null, ct);
            var cycle = new ReviewCycle();
            Apply(cycle, clean);
            _db.ReviewCycles.Add(cycle);
            await SaveAsync(clean.Name, ct);
            return ToDto(cycle);
        }, cancellationToken);
    }

    public Task<ReviewCycleDto> UpdateAsync(PerformanceActor actor, Guid cycleId, ReviewCycleInput input,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        EnsurePrivileged(actor, "change review cycles");
        ReviewCycleInput clean = Validate(input);
        return TransactionRunner.ExecuteAsync(_db, nameof(UpdateAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            ReviewCycle cycle = await LoadAsync(cycleId, ct);
            ModuleVersion.EnsureMatches(_db.Entry(cycle), expectedVersion, nameof(ReviewCycle), cycleId);
            await EnsureNameFreeAsync(clean.Name, cycleId, ct);
            Apply(cycle, clean);
            cycle.UpdatedAt = DateTimeOffset.UtcNow;
            await SaveAsync(clean.Name, ct);
            return ToDto(cycle);
        }, cancellationToken);
    }

    public Task DeleteAsync(PerformanceActor actor, Guid cycleId, CancellationToken cancellationToken = default)
    {
        EnsurePrivileged(actor, "delete review cycles");
        return TransactionRunner.ExecuteAsync(_db, nameof(DeleteAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            ReviewCycle cycle = await LoadAsync(cycleId, ct);
            if (await _db.PerformanceReviews.AnyAsync(r => r.CycleId == cycleId, ct))
            {
                throw new ReviewCycleConflictException($"Review cycle '{cycleId}' already has reviews and cannot be deleted.");
            }
            _db.ReviewCycles.Remove(cycle);
            await _db.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);
    }

    public async Task<ReviewCycleDto> GetAsync(Guid cycleId, CancellationToken cancellationToken = default) =>
        ToDto(await LoadAsync(cycleId, cancellationToken));

    public async Task<PagedResult<ReviewCycleDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        int total = await _db.ReviewCycles.CountAsync(cancellationToken);
        List<ReviewCycle> rows = await _db.ReviewCycles
            .OrderByDescending(c => c.PeriodStart).ThenBy(c => c.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<ReviewCycleDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    private static void EnsurePrivileged(PerformanceActor actor, string action)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (!actor.IsPrivileged)
        {
            throw new PerformanceAccessDeniedException(actor.EmployeeId, action);
        }
    }

    private static ReviewCycleInput Validate(ReviewCycleInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        string name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0 || name.Length > 100)
        {
            throw new InvalidPerformanceException("Review cycle name is required and may be at most 100 characters.");
        }
        if (input.PeriodEnd < input.PeriodStart)
        {
            throw new InvalidPerformanceException($"Cycle period end {input.PeriodEnd:yyyy-MM-dd} is before start {input.PeriodStart:yyyy-MM-dd}.");
        }
        if (input.SelfAssessmentDueOn < input.PeriodStart)
        {
            throw new InvalidPerformanceException("Self-assessment due date must not be before the period start.");
        }
        if (input.ManagerReviewDueOn < input.SelfAssessmentDueOn)
        {
            throw new InvalidPerformanceException("Manager review due date must not be before the self-assessment due date.");
        }
        return input with { Name = name };
    }

    private static void Apply(ReviewCycle cycle, ReviewCycleInput input)
    {
        cycle.Name = input.Name;
        cycle.PeriodStart = input.PeriodStart;
        cycle.PeriodEnd = input.PeriodEnd;
        cycle.SelfAssessmentDueOn = input.SelfAssessmentDueOn;
        cycle.ManagerReviewDueOn = input.ManagerReviewDueOn;
    }

    private async Task EnsureNameFreeAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        if (await _db.ReviewCycles.AnyAsync(c => c.Name == name && c.Id != exceptId, ct))
        {
            throw new ReviewCycleConflictException($"A review cycle named '{name}' already exists.");
        }
    }

    private async Task SaveAsync(string name, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            throw new ReviewCycleConflictException($"A review cycle named '{name}' already exists.");
        }
    }

    private async Task<ReviewCycle> LoadAsync(Guid cycleId, CancellationToken ct) =>
        await _db.ReviewCycles.FirstOrDefaultAsync(c => c.Id == cycleId, ct)
            ?? throw new EntityNotFoundException(nameof(ReviewCycle), cycleId);

    private ReviewCycleDto ToDto(ReviewCycle c) =>
        new(c.Id, c.Name, c.PeriodStart, c.PeriodEnd, c.SelfAssessmentDueOn, c.ManagerReviewDueOn, c.CreatedAt, c.UpdatedAt,
            ModuleVersion.Format(_db.Entry(c)));
}
