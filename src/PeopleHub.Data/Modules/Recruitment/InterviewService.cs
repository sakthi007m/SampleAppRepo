using System.Data;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Recruitment;

public interface IInterviewService
{
    /// <summary>
    /// Schedules an interview for an application in Screening or Interviewing. The time must be in the future, the
    /// interviewer must be an Active employee with no Scheduled interview overlapping [start, start + duration).
    /// Duration defaults to 60 minutes and must be 5-480.
    /// </summary>
    Task<InterviewView> ScheduleAsync(
        Guid jobApplicationId, Guid interviewerId, DateTimeOffset scheduledAt, int? durationMinutes = null, CancellationToken ct = default);
    Task<InterviewView> GetAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<InterviewView>> ListAsync(InterviewFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default);

    /// <summary>Scheduled to Completed with a 0-10 score and optional feedback.</summary>
    Task<InterviewView> CompleteAsync(Guid id, int score, string? feedback, CancellationToken ct = default);

    /// <summary>Scheduled to Cancelled.</summary>
    Task<InterviewView> CancelAsync(Guid id, CancellationToken ct = default);
}

public sealed class InterviewService : IInterviewService
{
    private readonly PeopleHubDbContext _db;
    private readonly TimeProvider _time;

    public InterviewService(PeopleHubDbContext db, TimeProvider? timeProvider = null)
    {
        _db = db;
        _time = timeProvider ?? TimeProvider.System;
    }

    public async Task<InterviewView> ScheduleAsync(
        Guid jobApplicationId, Guid interviewerId, DateTimeOffset scheduledAt, int? durationMinutes = null, CancellationToken ct = default)
    {
        int duration = durationMinutes ?? RecruitmentRules.InterviewSlotMinutes;
        if (duration is < RecruitmentRules.MinInterviewMinutes or > RecruitmentRules.MaxInterviewMinutes)
        {
            throw new InvalidRecruitmentException(
                $"Interview duration must be between {RecruitmentRules.MinInterviewMinutes} and {RecruitmentRules.MaxInterviewMinutes} minutes.");
        }
        DateTimeOffset at = scheduledAt.ToUniversalTime();
        if (at <= _time.GetUtcNow())
        {
            throw new InvalidRecruitmentException($"Interview time {at:u} must be in the future.");
        }

        // Serializable so two concurrent bookings of the same interviewer cannot both pass the overlap check.
        Guid id = await TransactionRunner.ExecuteAsync(_db, "ScheduleInterview", IsolationLevel.Serializable, async token =>
        {
            _db.ChangeTracker.Clear();
            ApplicationStatus? status = await _db.JobApplications.AsNoTracking()
                .Where(a => a.Id == jobApplicationId).Select(a => (ApplicationStatus?)a.Status).FirstOrDefaultAsync(token);
            if (status is null) throw new EntityNotFoundException(nameof(JobApplication), jobApplicationId);
            if (status is not (ApplicationStatus.Screening or ApplicationStatus.Interviewing))
            {
                throw new InvalidStateTransitionException(
                    $"Application '{jobApplicationId}' is {status}; interviews can be scheduled only in Screening or Interviewing.");
            }
            await EmployeeGuard.EnsureActiveAsync(_db, interviewerId, token);

            // An overlapping interview starts after (at - longest duration) and before this one ends.
            DateTimeOffset end = at.AddMinutes(duration);
            DateTimeOffset windowStart = at.AddMinutes(-RecruitmentRules.MaxInterviewMinutes);
            var nearby = await _db.Interviews.AsNoTracking()
                .Where(i => i.InterviewerId == interviewerId && i.Status == InterviewStatus.Scheduled
                            && i.ScheduledAt > windowStart && i.ScheduledAt < end)
                .Select(i => new { i.ScheduledAt, i.DurationMinutes })
                .ToListAsync(token);
            DateTimeOffset? conflict = nearby
                .Where(i => i.ScheduledAt.AddMinutes(i.DurationMinutes) > at)
                .OrderBy(i => i.ScheduledAt)
                .Select(i => (DateTimeOffset?)i.ScheduledAt)
                .FirstOrDefault();
            if (conflict is DateTimeOffset conflictingAt)
            {
                throw new InterviewOverlapException(interviewerId, at, conflictingAt);
            }

            var interview = new Interview
            {
                JobApplicationId = jobApplicationId,
                InterviewerId = interviewerId,
                ScheduledAt = at,
                DurationMinutes = duration,
                Status = InterviewStatus.Scheduled,
            };
            _db.Interviews.Add(interview);
            await _db.SaveChangesAsync(token);
            return interview.Id;
        }, ct);

        return await GetAsync(id, ct);
    }

    public async Task<InterviewView> GetAsync(Guid id, CancellationToken ct = default) =>
        await _db.Interviews.AsNoTracking().Where(i => i.Id == id).Select(ToView).FirstOrDefaultAsync(ct)
            ?? throw new EntityNotFoundException(nameof(Interview), id);

    public async Task<PagedResult<InterviewView>> ListAsync(
        InterviewFilter filter, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        Paging.Validate(page, pageSize);
        IQueryable<Interview> query = _db.Interviews.AsNoTracking();
        if (filter.JobApplicationId is Guid application) query = query.Where(i => i.JobApplicationId == application);
        if (filter.InterviewerId is Guid interviewer) query = query.Where(i => i.InterviewerId == interviewer);
        if (filter.Status is InterviewStatus status) query = query.Where(i => i.Status == status);
        if (filter.From is DateTimeOffset from) query = query.Where(i => i.ScheduledAt >= from);
        if (filter.To is DateTimeOffset to) query = query.Where(i => i.ScheduledAt <= to);

        int total = await query.CountAsync(ct);
        List<InterviewView> rows = await query
            .OrderBy(i => i.ScheduledAt).ThenBy(i => i.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(ToView)
            .ToListAsync(ct);
        return new PagedResult<InterviewView>(rows, page, pageSize, total);
    }

    public async Task<InterviewView> CompleteAsync(Guid id, int score, string? feedback, CancellationToken ct = default)
    {
        if (score is < 0 or > 10)
        {
            throw new InvalidRecruitmentException("Interview score must be between 0 and 10.");
        }
        if (feedback is { Length: > 4000 })
        {
            throw new InvalidRecruitmentException("Interview feedback must be at most 4000 characters.");
        }
        await ChangeStatusAsync(id, InterviewStatus.Completed, score, feedback, ct);
        return await GetAsync(id, ct);
    }

    public async Task<InterviewView> CancelAsync(Guid id, CancellationToken ct = default)
    {
        await ChangeStatusAsync(id, InterviewStatus.Cancelled, null, null, ct);
        return await GetAsync(id, ct);
    }

    // The conditional no-op update locks the Scheduled row so concurrent changes queue behind it;
    // the real change is a tracked save, so the audit interceptor sees it.
    private async Task ChangeStatusAsync(Guid id, InterviewStatus target, int? score, string? feedback, CancellationToken ct)
    {
        await TransactionRunner.ExecuteAsync(_db, "ChangeInterviewStatus", IsolationLevel.ReadCommitted, async token =>
        {
            _db.ChangeTracker.Clear();
            DateTimeOffset now = _time.GetUtcNow();
            int locked = await _db.Interviews
                .Where(i => i.Id == id && i.Status == InterviewStatus.Scheduled)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.UpdatedAt, now), token);
            if (locked == 0)
            {
                InterviewStatus? current = await _db.Interviews.AsNoTracking()
                    .Where(i => i.Id == id).Select(i => (InterviewStatus?)i.Status).FirstOrDefaultAsync(token);
                if (current is null) throw new EntityNotFoundException(nameof(Interview), id);
                throw new InvalidStateTransitionException($"Interview '{id}' is {current}; only a Scheduled interview can become {target}.");
            }

            Interview interview = await _db.Interviews.FirstAsync(i => i.Id == id, token);
            interview.Status = target;
            interview.Score = score;
            interview.Feedback = feedback;
            await _db.SaveChangesAsync(token);
            return true;
        }, ct);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Interview, InterviewView>> ToView =
        i => new InterviewView(i.Id, i.JobApplicationId, i.InterviewerId, i.ScheduledAt, i.Status, i.Score, i.Feedback, i.DurationMinutes);
}
