using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data.Services;

public sealed record ProjectHours(Guid ProjectId, decimal Hours);

public sealed record TimesheetWeeklySummary(Guid TimesheetId, decimal TotalHours, IReadOnlyList<ProjectHours> HoursByProject);

public interface ITimesheetService
{
    /// <summary>Returns the employee's timesheet for the week (a Monday), creating a Draft if none exists.</summary>
    Task<Timesheet> GetOrCreateDraftAsync(Guid employeeId, DateOnly weekStart, CancellationToken cancellationToken = default);

    /// <summary>Adds an entry, or updates the existing entry for the same project, task and day. Draft/Rejected sheets only.</summary>
    Task<TimesheetEntry> AddOrUpdateEntryAsync(Guid timesheetId, Guid projectId, Guid? taskId, DateOnly workDate,
        decimal hours, string? notes, CancellationToken cancellationToken = default);

    Task RemoveEntryAsync(Guid timesheetId, Guid entryId, CancellationToken cancellationToken = default);

    /// <summary>Draft or Rejected to Submitted; requires at least one entry.</summary>
    Task<Timesheet> SubmitAsync(Guid timesheetId, CancellationToken cancellationToken = default);

    Task<Timesheet> ApproveAsync(Guid timesheetId, Guid approverId, CancellationToken cancellationToken = default);

    Task<Timesheet> RejectAsync(Guid timesheetId, Guid approverId, string reason, CancellationToken cancellationToken = default);

    Task<TimesheetWeeklySummary> GetWeeklySummaryAsync(Guid timesheetId, CancellationToken cancellationToken = default);
}

public sealed class TimesheetService : ITimesheetService
{
    private const decimal MaxHoursPerDay = 24m;
    private const int MaxTextLength = 1000;

    private readonly PeopleHubDbContext _db;

    public TimesheetService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<Timesheet> GetOrCreateDraftAsync(Guid employeeId, DateOnly weekStart, CancellationToken cancellationToken = default)
    {
        if (weekStart.DayOfWeek != DayOfWeek.Monday)
        {
            throw new InvalidTimesheetException($"Week start {weekStart:yyyy-MM-dd} is a {weekStart.DayOfWeek}; it must be a Monday.");
        }

        try
        {
            return await GetOrCreateCoreAsync(employeeId, weekStart, cancellationToken);
        }
        catch (Exception ex) when (DbErrorClassifier.IsUniqueViolation(ex))
        {
            // A concurrent caller created the week's timesheet first; return theirs.
            _db.ChangeTracker.Clear();
            return await _db.Timesheets
                .FirstOrDefaultAsync(t => t.EmployeeId == employeeId && t.WeekStartDate == weekStart, cancellationToken)
                ?? throw new EntityNotFoundException(nameof(Timesheet), $"employee {employeeId}, week {weekStart:yyyy-MM-dd}");
        }
    }

    private Task<Timesheet> GetOrCreateCoreAsync(Guid employeeId, DateOnly weekStart, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(GetOrCreateDraftAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            await EmployeeGuard.EnsureActiveAsync(_db, employeeId, ct);

            Timesheet? existing = await _db.Timesheets
                .FirstOrDefaultAsync(t => t.EmployeeId == employeeId && t.WeekStartDate == weekStart, ct);
            if (existing is not null)
            {
                return existing;
            }

            var sheet = new Timesheet { EmployeeId = employeeId, WeekStartDate = weekStart, Status = TimesheetStatus.Draft };
            _db.Timesheets.Add(sheet);
            await _db.SaveChangesAsync(ct);
            return sheet;
        }, cancellationToken);
    }

    public Task<TimesheetEntry> AddOrUpdateEntryAsync(Guid timesheetId, Guid projectId, Guid? taskId, DateOnly workDate,
        decimal hours, string? notes, CancellationToken cancellationToken = default)
    {
        if (hours <= 0m || hours > MaxHoursPerDay)
        {
            throw new InvalidTimesheetException($"Hours must be greater than 0 and at most {MaxHoursPerDay}; got {hours}.");
        }
        if (decimal.Round(hours, 2) != hours)
        {
            throw new InvalidTimesheetException($"Hours may have at most 2 decimal places; got {hours}.");
        }
        if (notes is not null && notes.Length > MaxTextLength)
        {
            throw new InvalidTimesheetException($"Notes may be at most {MaxTextLength} characters; got {notes.Length}.");
        }

        // Serializable so two concurrent entries for the same day cannot both pass the 24h check.
        return TransactionRunner.ExecuteAsync(_db, nameof(AddOrUpdateEntryAsync), IsolationLevel.Serializable, async ct =>
        {
            Timesheet sheet = await LoadSheetAsync(timesheetId, ct);
            EnsureEditable(sheet);
            await EmployeeGuard.EnsureActiveAsync(_db, sheet.EmployeeId, ct);

            DateOnly weekEnd = sheet.WeekStartDate.AddDays(6);
            if (workDate < sheet.WeekStartDate || workDate > weekEnd)
            {
                throw new InvalidTimesheetException(
                    $"Work date {workDate:yyyy-MM-dd} is outside the timesheet week {sheet.WeekStartDate:yyyy-MM-dd} to {weekEnd:yyyy-MM-dd}.");
            }

            if (!await _db.Projects.AnyAsync(p => p.Id == projectId, ct))
            {
                throw new EntityNotFoundException(nameof(Project), projectId);
            }

            bool assigned = await _db.ProjectAssignments.AnyAsync(a =>
                a.ProjectId == projectId && a.EmployeeId == sheet.EmployeeId
                && a.StartDate <= workDate && (a.EndDate == null || a.EndDate >= workDate), ct);
            if (!assigned)
            {
                throw new ProjectAssignmentRequiredException(sheet.EmployeeId, projectId, workDate);
            }

            if (taskId.HasValue && !await _db.Tasks.AnyAsync(t => t.Id == taskId.Value && t.ProjectId == projectId, ct))
            {
                throw new InvalidTimesheetException($"Task '{taskId}' does not exist in project '{projectId}'.");
            }

            List<TimesheetEntry> dayEntries = await _db.TimesheetEntries
                .Where(e => e.TimesheetId == timesheetId && e.WorkDate == workDate)
                .ToListAsync(ct);
            TimesheetEntry? entry = dayEntries.FirstOrDefault(e => e.ProjectId == projectId && e.TaskId == taskId);

            decimal otherHours = dayEntries.Where(e => e != entry).Sum(e => e.Hours);
            if (otherHours + hours > MaxHoursPerDay)
            {
                throw new DailyHoursExceededException(timesheetId, workDate, otherHours + hours);
            }

            if (entry is null)
            {
                entry = new TimesheetEntry { TimesheetId = timesheetId, ProjectId = projectId, TaskId = taskId, WorkDate = workDate };
                _db.TimesheetEntries.Add(entry);
            }
            entry.Hours = hours;
            entry.Notes = notes;

            // Touch the sheet so its row version changes and concurrent edits are detected.
            sheet.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return entry;
        }, cancellationToken);
    }

    public Task RemoveEntryAsync(Guid timesheetId, Guid entryId, CancellationToken cancellationToken = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(RemoveEntryAsync), IsolationLevel.ReadCommitted, async ct =>
        {
            Timesheet sheet = await LoadSheetAsync(timesheetId, ct);
            EnsureEditable(sheet);

            TimesheetEntry entry = await _db.TimesheetEntries
                .FirstOrDefaultAsync(e => e.Id == entryId && e.TimesheetId == timesheetId, ct)
                ?? throw new EntityNotFoundException(nameof(TimesheetEntry), entryId);

            _db.TimesheetEntries.Remove(entry);
            sheet.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);
    }

    public Task<Timesheet> SubmitAsync(Guid timesheetId, CancellationToken cancellationToken = default)
    {
        return TransactionRunner.ExecuteAsync(_db, nameof(SubmitAsync), IsolationLevel.Serializable, async ct =>
        {
            Timesheet sheet = await LoadSheetAsync(timesheetId, ct);
            EnsureEditable(sheet);
            await EmployeeGuard.EnsureActiveAsync(_db, sheet.EmployeeId, ct);

            if (!await _db.TimesheetEntries.AnyAsync(e => e.TimesheetId == timesheetId, ct))
            {
                throw new InvalidTimesheetException($"Timesheet '{timesheetId}' has no entries and cannot be submitted.");
            }

            sheet.Status = TimesheetStatus.Submitted;
            sheet.SubmittedAt = DateTimeOffset.UtcNow;
            sheet.FirstSubmittedAt ??= sheet.SubmittedAt;
            sheet.RejectedById = null;
            sheet.RejectionReason = null;
            sheet.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return sheet;
        }, cancellationToken);
    }

    public Task<Timesheet> ApproveAsync(Guid timesheetId, Guid approverId, CancellationToken cancellationToken = default)
    {
        return ReviewAsync(nameof(ApproveAsync), timesheetId, approverId, sheet =>
        {
            sheet.Status = TimesheetStatus.Approved;
            sheet.ApprovedById = approverId;
        }, cancellationToken);
    }

    public Task<Timesheet> RejectAsync(Guid timesheetId, Guid approverId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidTimesheetException("A rejection reason is required.");
        }
        if (reason.Length > MaxTextLength)
        {
            throw new InvalidTimesheetException($"Rejection reason may be at most {MaxTextLength} characters; got {reason.Length}.");
        }

        return ReviewAsync(nameof(RejectAsync), timesheetId, approverId, sheet =>
        {
            sheet.Status = TimesheetStatus.Rejected;
            sheet.RejectedById = approverId;
            sheet.RejectionReason = reason;
        }, cancellationToken);
    }

    private Task<Timesheet> ReviewAsync(string operation, Guid timesheetId, Guid approverId, Action<Timesheet> apply, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, operation, IsolationLevel.ReadCommitted, async ct =>
        {
            Timesheet sheet = await LoadSheetAsync(timesheetId, ct);
            if (sheet.Status != TimesheetStatus.Submitted)
            {
                throw new InvalidStateTransitionException(
                    $"Timesheet '{timesheetId}' is {sheet.Status}; only Submitted timesheets can be approved or rejected.");
            }

            await EmployeeGuard.EnsureActiveAsync(_db, approverId, ct);
            if (approverId == sheet.EmployeeId)
            {
                throw new SelfApprovalNotAllowedException(timesheetId, approverId);
            }

            apply(sheet);
            sheet.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return sheet;
        }, cancellationToken);
    }

    public async Task<TimesheetWeeklySummary> GetWeeklySummaryAsync(Guid timesheetId, CancellationToken cancellationToken = default)
    {
        if (!await _db.Timesheets.AnyAsync(t => t.Id == timesheetId, cancellationToken))
        {
            throw new EntityNotFoundException(nameof(Timesheet), timesheetId);
        }

        var rows = await _db.TimesheetEntries.AsNoTracking()
            .Where(e => e.TimesheetId == timesheetId)
            .Select(e => new { e.ProjectId, e.Hours })
            .ToListAsync(cancellationToken);

        List<ProjectHours> perProject = rows
            .GroupBy(e => e.ProjectId)
            .Select(g => new ProjectHours(g.Key, g.Sum(e => e.Hours)))
            .OrderBy(p => p.ProjectId)
            .ToList();

        return new TimesheetWeeklySummary(timesheetId, perProject.Sum(p => p.Hours), perProject);
    }

    private async Task<Timesheet> LoadSheetAsync(Guid timesheetId, CancellationToken ct)
    {
        Timesheet? sheet = await _db.Timesheets.FirstOrDefaultAsync(t => t.Id == timesheetId, ct);
        return sheet ?? throw new EntityNotFoundException(nameof(Timesheet), timesheetId);
    }

    private static void EnsureEditable(Timesheet sheet)
    {
        if (sheet.Status != TimesheetStatus.Draft && sheet.Status != TimesheetStatus.Rejected)
        {
            throw new InvalidStateTransitionException(
                $"Timesheet '{sheet.Id}' is {sheet.Status}; only Draft or Rejected timesheets can be changed.");
        }
    }
}
