using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Performance;

public interface IReviewService
{
    /// <summary>Creates a Draft review for the period. The actor becomes the reviewer; must be the employee's manager or HR/Admin, and not the employee.</summary>
    Task<ReviewDto> CreateAsync(PerformanceActor actor, Guid employeeId, DateOnly periodStart, DateOnly periodEnd,
        CancellationToken cancellationToken = default);

    /// <summary>Creates a Draft review for a review cycle; the period comes from the cycle. One review per employee and cycle.</summary>
    Task<ReviewDto> CreateForCycleAsync(PerformanceActor actor, Guid employeeId, Guid cycleId,
        CancellationToken cancellationToken = default);

    /// <summary>The reviewed employee writes (or rewrites) their self-assessment while the review is a Draft.</summary>
    Task<ReviewDto> SubmitSelfAssessmentAsync(PerformanceActor actor, Guid reviewId, string selfAssessment,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    /// <summary>The reviewer (or HR/Admin) writes feedback and an optional hand-entered rating (0-10) while the review is a Draft.</summary>
    Task<ReviewDto> SetManagerFeedbackAsync(PerformanceActor actor, Guid reviewId, string feedback, decimal? rating,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    /// <summary>Draft to Submitted (final). Requires manager feedback. Nothing but acknowledgement can change afterwards.</summary>
    Task<ReviewDto> FinalizeAsync(PerformanceActor actor, Guid reviewId,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    /// <summary>The reviewed employee confirms they have read a finalized review.</summary>
    Task<ReviewDto> AcknowledgeAsync(PerformanceActor actor, Guid reviewId,
        string? expectedVersion = null, CancellationToken cancellationToken = default);

    Task<ReviewDto> GetAsync(PerformanceActor actor, Guid reviewId, CancellationToken cancellationToken = default);

    /// <summary>Review history of one employee, newest period first.</summary>
    Task<PagedResult<ReviewDto>> ListHistoryAsync(PerformanceActor actor, Guid employeeId, int page, int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Reviews of the actor's direct reports (all employees for HR/Admin).</summary>
    Task<PagedResult<ReviewDto>> ListTeamAsync(PerformanceActor actor, ReviewStatus? status, int page, int pageSize,
        CancellationToken cancellationToken = default);
}

public sealed class ReviewService : IReviewService
{
    private const int MaxTextLength = 1800;
    private const int TextColumnLength = 2000;

    private static readonly JsonSerializerOptions NotesJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Rows written before the dedicated columns existed keep both texts as JSON (or plain manager text) in Comments.</summary>
    private sealed record LegacyNotes(string? SelfAssessment, string? ManagerFeedback);

    private readonly PeopleHubDbContext _db;

    public ReviewService(PeopleHubDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public Task<ReviewDto> CreateAsync(PerformanceActor actor, Guid employeeId, DateOnly periodStart, DateOnly periodEnd,
        CancellationToken cancellationToken = default)
    {
        if (periodEnd < periodStart)
        {
            throw new InvalidPerformanceException($"Review period end {periodEnd:yyyy-MM-dd} is before start {periodStart:yyyy-MM-dd}.");
        }
        return CreateCoreAsync(nameof(CreateAsync), actor, employeeId, null, periodStart, periodEnd, cancellationToken);
    }

    public Task<ReviewDto> CreateForCycleAsync(PerformanceActor actor, Guid employeeId, Guid cycleId,
        CancellationToken cancellationToken = default) =>
        CreateCoreAsync(nameof(CreateForCycleAsync), actor, employeeId, cycleId, default, default, cancellationToken);

    private Task<ReviewDto> CreateCoreAsync(string operation, PerformanceActor actor, Guid employeeId, Guid? cycleId,
        DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken)
    {
        // Serializable only guards the cycle-less overlap check, which has no row to version; cycle reviews also have a unique index.
        return TransactionRunner.ExecuteAsync(_db, operation, IsolationLevel.Serializable, async ct =>
        {
            PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, employeeId, ct);
            if (relation.IsSelf)
            {
                throw new PerformanceAccessDeniedException(actor.EmployeeId, "create a review for themselves");
            }
            if (!relation.CanManage)
            {
                throw new PerformanceAccessDeniedException(actor.EmployeeId, $"create reviews for employee '{employeeId}'");
            }
            await EmployeeGuard.EnsureActiveAsync(_db, employeeId, ct);

            if (cycleId is Guid id)
            {
                ReviewCycle cycle = await _db.ReviewCycles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
                    ?? throw new EntityNotFoundException(nameof(ReviewCycle), id);
                periodStart = cycle.PeriodStart;
                periodEnd = cycle.PeriodEnd;
                if (await _db.PerformanceReviews.AnyAsync(r => r.EmployeeId == employeeId && r.CycleId == id, ct))
                {
                    throw new DuplicateReviewCycleException(employeeId, id);
                }
            }
            else if (await _db.PerformanceReviews.AnyAsync(r =>
                         r.EmployeeId == employeeId && r.PeriodStart <= periodEnd && r.PeriodEnd >= periodStart, ct))
            {
                throw new DuplicateReviewPeriodException(employeeId, periodStart, periodEnd);
            }

            var review = new PerformanceReview
            {
                EmployeeId = employeeId,
                ReviewerId = actor.EmployeeId,
                PeriodStart = periodStart,
                PeriodEnd = periodEnd,
                CycleId = cycleId,
                Status = ReviewStatus.Draft,
            };
            _db.PerformanceReviews.Add(review);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (cycleId is not null && DbErrorClassifier.IsUniqueViolation(ex))
            {
                throw new DuplicateReviewCycleException(employeeId, cycleId.Value);
            }
            return ToDto(review, hideManagerPart: false);
        }, cancellationToken);
    }

    public Task<ReviewDto> SubmitSelfAssessmentAsync(PerformanceActor actor, Guid reviewId, string selfAssessment,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        string text = ValidateText(selfAssessment, "Self-assessment");
        return MutateAsync(nameof(SubmitSelfAssessmentAsync), reviewId, expectedVersion, async (review, ct) =>
        {
            PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, review.EmployeeId, ct);
            if (!relation.IsSelf)
            {
                throw new PerformanceAccessDeniedException(actor.EmployeeId, $"write the self-assessment of review '{reviewId}'");
            }
            EnsureDraft(review);

            MigrateLegacy(review);
            review.SelfAssessment = text;
            review.SelfAssessedAt = DateTimeOffset.UtcNow;
            return true;
        }, hideManagerPart: true, cancellationToken);
    }

    public Task<ReviewDto> SetManagerFeedbackAsync(PerformanceActor actor, Guid reviewId, string feedback, decimal? rating,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        string text = ValidateText(feedback, "Manager feedback");
        if (rating is decimal value && (value < 0m || value > 10m || decimal.Round(value, 2) != value))
        {
            throw new InvalidPerformanceException($"Rating must be between 0 and 10 with at most 2 decimal places; got {value}.");
        }

        return MutateAsync(nameof(SetManagerFeedbackAsync), reviewId, expectedVersion, async (review, ct) =>
        {
            await EnsureReviewerAsync(actor, review, "write feedback for", ct);
            EnsureDraft(review);

            MigrateLegacy(review);
            review.ManagerFeedback = text;
            review.Rating = rating;
            return true;
        }, hideManagerPart: false, cancellationToken);
    }

    public Task<ReviewDto> FinalizeAsync(PerformanceActor actor, Guid reviewId,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        return MutateAsync(nameof(FinalizeAsync), reviewId, expectedVersion, async (review, ct) =>
        {
            await EnsureReviewerAsync(actor, review, "finalize", ct);
            EnsureDraft(review);

            MigrateLegacy(review);
            if (string.IsNullOrWhiteSpace(review.ManagerFeedback))
            {
                throw new InvalidPerformanceException($"Review '{reviewId}' needs manager feedback before it can be finalized.");
            }

            review.Status = ReviewStatus.Submitted;
            review.FinalizedAt = DateTimeOffset.UtcNow;
            return true;
        }, hideManagerPart: false, cancellationToken);
    }

    public Task<ReviewDto> AcknowledgeAsync(PerformanceActor actor, Guid reviewId,
        string? expectedVersion = null, CancellationToken cancellationToken = default)
    {
        return MutateAsync(nameof(AcknowledgeAsync), reviewId, expectedVersion, async (review, ct) =>
        {
            PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, review.EmployeeId, ct);
            if (!relation.IsSelf)
            {
                throw new PerformanceAccessDeniedException(actor.EmployeeId, $"acknowledge review '{reviewId}'");
            }
            if (review.Status != ReviewStatus.Submitted)
            {
                throw new InvalidStateTransitionException($"Review '{reviewId}' is {review.Status}; only finalized (Submitted) reviews can be acknowledged.");
            }

            review.Status = ReviewStatus.Acknowledged;
            review.AcknowledgedAt = DateTimeOffset.UtcNow;
            return true;
        }, hideManagerPart: false, cancellationToken);
    }

    public async Task<ReviewDto> GetAsync(PerformanceActor actor, Guid reviewId, CancellationToken cancellationToken = default)
    {
        PerformanceReview review = await _db.PerformanceReviews.FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken)
            ?? throw new EntityNotFoundException(nameof(PerformanceReview), reviewId);
        PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, review.EmployeeId, cancellationToken);
        if (!relation.CanView && review.ReviewerId != actor.EmployeeId)
        {
            throw new PerformanceAccessDeniedException(actor.EmployeeId, $"view review '{reviewId}'");
        }
        return ToDto(review, HideManagerPart(review, relation, actor));
    }

    public async Task<PagedResult<ReviewDto>> ListHistoryAsync(PerformanceActor actor, Guid employeeId, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, employeeId, cancellationToken);
        if (!relation.CanView)
        {
            throw new PerformanceAccessDeniedException(actor.EmployeeId, $"view reviews of employee '{employeeId}'");
        }

        IQueryable<PerformanceReview> query = _db.PerformanceReviews.Where(r => r.EmployeeId == employeeId);
        return await PageAsync(query, page, pageSize, review => HideManagerPart(review, relation, actor), cancellationToken);
    }

    public async Task<PagedResult<ReviewDto>> ListTeamAsync(PerformanceActor actor, ReviewStatus? status, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        Paging.Validate(page, pageSize);
        await EmployeeGuard.EnsureActiveAsync(_db, actor.EmployeeId, cancellationToken);

        IQueryable<Guid> team = PerformanceAccess.TeamMemberIds(_db, actor);
        IQueryable<PerformanceReview> query = _db.PerformanceReviews
            .Where(r => team.Contains(r.EmployeeId) && r.EmployeeId != actor.EmployeeId);
        if (status is ReviewStatus reviewStatus)
        {
            query = query.Where(r => r.Status == reviewStatus);
        }
        return await PageAsync(query, page, pageSize, _ => false, cancellationToken);
    }

    /// <summary>
    /// Loads the review tracked, applies the change, and saves under the row version. A concurrent writer makes the save
    /// fail; the runner then reloads and re-applies, so a second finalize sees a non-Draft review and fails with 409.
    /// </summary>
    private Task<ReviewDto> MutateAsync(string operation, Guid reviewId, string? expectedVersion,
        Func<PerformanceReview, CancellationToken, Task<bool>> apply, bool hideManagerPart, CancellationToken cancellationToken)
    {
        return TransactionRunner.ExecuteAsync(_db, operation, IsolationLevel.ReadCommitted, async ct =>
        {
            PerformanceReview review = await LoadAsync(reviewId, ct);
            ModuleVersion.EnsureMatches(_db.Entry(review), expectedVersion, nameof(PerformanceReview), reviewId);
            await apply(review, ct);
            review.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
            return ToDto(review, hideManagerPart);
        }, cancellationToken);
    }

    private async Task<PagedResult<ReviewDto>> PageAsync(
        IQueryable<PerformanceReview> query, int page, int pageSize, Func<PerformanceReview, bool> hideManagerPart, CancellationToken ct)
    {
        int total = await query.CountAsync(ct);
        List<PerformanceReview> rows = await query
            .OrderByDescending(r => r.PeriodStart).ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return new PagedResult<ReviewDto>(rows.Select(r => ToDto(r, hideManagerPart(r))).ToList(), page, pageSize, total);
    }

    /// <summary>The reviewed employee does not see the manager's draft feedback or rating until the review is finalized.</summary>
    private static bool HideManagerPart(PerformanceReview review, PerformanceRelation relation, PerformanceActor actor) =>
        review.Status == ReviewStatus.Draft && relation.IsSelf && review.ReviewerId != actor.EmployeeId && !actor.IsPrivileged;

    private async Task EnsureReviewerAsync(PerformanceActor actor, PerformanceReview review, string action, CancellationToken ct)
    {
        PerformanceRelation relation = await PerformanceAccess.ResolveAsync(_db, actor, review.EmployeeId, ct);
        bool isReviewer = review.ReviewerId == actor.EmployeeId;
        if (relation.IsSelf || !(isReviewer || actor.IsPrivileged))
        {
            throw new PerformanceAccessDeniedException(actor.EmployeeId, $"{action} review '{review.Id}'");
        }
    }

    private async Task<PerformanceReview> LoadAsync(Guid reviewId, CancellationToken ct)
    {
        return await _db.PerformanceReviews.FirstOrDefaultAsync(r => r.Id == reviewId, ct)
            ?? throw new EntityNotFoundException(nameof(PerformanceReview), reviewId);
    }

    private static void EnsureDraft(PerformanceReview review)
    {
        if (review.Status != ReviewStatus.Draft)
        {
            throw new ReviewFinalizedException(review.Id, review.Status);
        }
    }

    /// <summary>Moves texts still stored in Comments into the dedicated columns the first time the row is written.</summary>
    private static void MigrateLegacy(PerformanceReview review)
    {
        if (string.IsNullOrWhiteSpace(review.Comments))
        {
            return;
        }
        LegacyNotes legacy = ReadLegacy(review.Comments);
        review.SelfAssessment ??= Truncate(legacy.SelfAssessment);
        review.ManagerFeedback ??= Truncate(legacy.ManagerFeedback);
        review.Comments = null;
    }

    private static LegacyNotes ReadLegacy(string? comments)
    {
        if (string.IsNullOrWhiteSpace(comments))
        {
            return new LegacyNotes(null, null);
        }
        try
        {
            return JsonSerializer.Deserialize<LegacyNotes>(comments, NotesJson) ?? new LegacyNotes(null, null);
        }
        catch (JsonException)
        {
            // Plain text comments are treated as the manager's feedback.
            return new LegacyNotes(null, comments);
        }
    }

    private static string? Truncate(string? value) =>
        value is not null && value.Length > TextColumnLength ? value[..TextColumnLength] : value;

    private static string ValidateText(string? value, string label)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0 || text.Length > MaxTextLength)
        {
            throw new InvalidPerformanceException($"{label} is required and may be at most {MaxTextLength} characters.");
        }
        return text;
    }

    private ReviewDto ToDto(PerformanceReview r, bool hideManagerPart)
    {
        LegacyNotes legacy = ReadLegacy(r.Comments);
        string? self = r.SelfAssessment ?? legacy.SelfAssessment;
        string? feedback = r.ManagerFeedback ?? legacy.ManagerFeedback;
        return new ReviewDto(r.Id, r.EmployeeId, r.ReviewerId, r.PeriodStart, r.PeriodEnd, r.Status,
            self,
            hideManagerPart ? null : feedback,
            hideManagerPart ? null : r.Rating,
            r.CreatedAt, r.UpdatedAt,
            r.CycleId, r.SelfAssessedAt, r.FinalizedAt, r.AcknowledgedAt,
            ModuleVersion.Format(_db.Entry(r)));
    }
}
