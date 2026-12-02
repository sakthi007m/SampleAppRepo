using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

public interface IJobOpeningService
{
    Task<JobOpeningView> CreateAsync(JobOpeningInput input, CancellationToken ct = default);
    Task<JobOpeningView> UpdateAsync(Guid id, JobOpeningInput input, CancellationToken ct = default);
    Task<JobOpeningView> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<JobOpeningView>> ListAsync(JobOpeningFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default);

    /// <summary>Draft to Open; stamps OpenedOn with today (UTC).</summary>
    Task<JobOpeningView> OpenAsync(Guid id, CancellationToken ct = default);

    /// <summary>Open to Closed; stamps ClosedOn.</summary>
    Task<JobOpeningView> CloseAsync(Guid id, CancellationToken ct = default);

    /// <summary>Deletes a Draft opening that has no applications.</summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class JobOpeningService : IJobOpeningService
{
    private readonly PeopleHubDbContext _db;
    private readonly TimeProvider _time;

    public JobOpeningService(PeopleHubDbContext db, TimeProvider? timeProvider = null)
    {
        _db = db;
        _time = timeProvider ?? TimeProvider.System;
    }

    private DateOnly Today => DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);

    public async Task<JobOpeningView> CreateAsync(JobOpeningInput input, CancellationToken ct = default)
    {
        await ValidateAsync(input, ct);
        var opening = new JobOpening
        {
            Title = input.Title.Trim(),
            Description = input.Description,
            DepartmentId = input.DepartmentId,
            DesignationId = input.DesignationId,
            Positions = input.Positions,
            OpenedOn = Today,
            Status = JobOpeningStatus.Draft,
        };
        _db.JobOpenings.Add(opening);
        await _db.SaveChangesAsync(ct);
        return ToView(opening);
    }

    public async Task<JobOpeningView> UpdateAsync(Guid id, JobOpeningInput input, CancellationToken ct = default)
    {
        await ValidateAsync(input, ct);
        JobOpening opening = await LoadAsync(id, ct);
        if (opening.Status == JobOpeningStatus.Closed)
        {
            throw new InvalidStateTransitionException($"Job opening '{id}' is Closed and cannot be edited.");
        }
        opening.Title = input.Title.Trim();
        opening.Description = input.Description;
        opening.DepartmentId = input.DepartmentId;
        opening.DesignationId = input.DesignationId;
        opening.Positions = input.Positions;
        await _db.SaveChangesAsync(ct);
        return ToView(opening);
    }

    public async Task<JobOpeningView> GetAsync(Guid id, CancellationToken ct = default) =>
        ToView(await _db.JobOpenings.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(JobOpening), id));

    public async Task<PagedResult<JobOpeningView>> ListAsync(
        JobOpeningFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<JobOpening> query = _db.JobOpenings.AsNoTracking();
        if (filter.Status is JobOpeningStatus status) query = query.Where(o => o.Status == status);
        if (filter.DepartmentId is Guid department) query = query.Where(o => o.DepartmentId == department);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string term = filter.Search.Trim().ToLower();
            query = query.Where(o => o.Title.ToLower().Contains(term));
        }

        int total = await query.CountAsync(ct);
        List<JobOpening> rows = await query
            .OrderByDescending(o => o.OpenedOn).ThenBy(o => o.Title).ThenBy(o => o.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<JobOpeningView>(rows.Select(ToView).ToList(), page, pageSize, total);
    }

    public async Task<JobOpeningView> OpenAsync(Guid id, CancellationToken ct = default)
    {
        JobOpening opening = await LoadAsync(id, ct);
        if (opening.Status != JobOpeningStatus.Draft)
        {
            throw new InvalidStateTransitionException($"Job opening '{id}' is {opening.Status}; only Draft openings can be opened.");
        }
        opening.Status = JobOpeningStatus.Open;
        opening.OpenedOn = Today;
        await _db.SaveChangesAsync(ct);
        return ToView(opening);
    }

    public async Task<JobOpeningView> CloseAsync(Guid id, CancellationToken ct = default)
    {
        JobOpening opening = await LoadAsync(id, ct);
        if (opening.Status != JobOpeningStatus.Open)
        {
            throw new InvalidStateTransitionException($"Job opening '{id}' is {opening.Status}; only Open openings can be closed.");
        }
        DateOnly today = Today;
        opening.Status = JobOpeningStatus.Closed;
        opening.ClosedOn = today > opening.OpenedOn ? today : opening.OpenedOn;
        await _db.SaveChangesAsync(ct);
        return ToView(opening);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        JobOpening opening = await LoadAsync(id, ct);
        if (opening.Status != JobOpeningStatus.Draft)
        {
            throw new InvalidStateTransitionException($"Job opening '{id}' is {opening.Status}; only Draft openings can be deleted.");
        }
        if (await _db.JobApplications.AnyAsync(a => a.JobOpeningId == id, ct))
        {
            throw new InvalidStateTransitionException($"Job opening '{id}' has applications and cannot be deleted.");
        }
        _db.JobOpenings.Remove(opening);
        await _db.SaveChangesAsync(ct);
    }

    private async Task<JobOpening> LoadAsync(Guid id, CancellationToken ct) =>
        await _db.JobOpenings.FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(JobOpening), id);

    private async Task ValidateAsync(JobOpeningInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 200)
        {
            throw new InvalidRecruitmentException("Job opening title is required and must be at most 200 characters.");
        }
        if (input.Positions < 1)
        {
            throw new InvalidRecruitmentException("Job opening positions must be at least 1.");
        }
        if (!await _db.Departments.AnyAsync(d => d.Id == input.DepartmentId, ct))
        {
            throw new EntityNotFoundException(nameof(Department), input.DepartmentId);
        }
        if (input.DesignationId is Guid designation && !await _db.Designations.AnyAsync(d => d.Id == designation, ct))
        {
            throw new EntityNotFoundException(nameof(Designation), designation);
        }
    }

    private static JobOpeningView ToView(JobOpening o) =>
        new(o.Id, o.Title, o.Description, o.DepartmentId, o.DesignationId, o.Positions, o.OpenedOn, o.ClosedOn, o.Status);
}
