using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Performance;

/// <summary>The employee making a request. IsPrivileged (HR or Admin role) is decided by the caller, never by this module.</summary>
public sealed record PerformanceActor(Guid EmployeeId, bool IsPrivileged = false);

public sealed record GoalDto(
    Guid Id,
    Guid EmployeeId,
    Guid? ReviewId,
    string Title,
    string? Description,
    DateOnly? DueDate,
    decimal ProgressPercent,
    GoalStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? Version = null);

/// <summary>
/// A review. SelfAssessment is written by the employee, ManagerFeedback and Rating by the reviewer; the rating is
/// entered by hand and never computed. While a review is a Draft, the reviewed employee does not see the manager part.
/// </summary>
public sealed record ReviewDto(
    Guid Id,
    Guid EmployeeId,
    Guid ReviewerId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    ReviewStatus Status,
    string? SelfAssessment,
    string? ManagerFeedback,
    decimal? Rating,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid? CycleId = null,
    DateTimeOffset? SelfAssessedAt = null,
    DateTimeOffset? FinalizedAt = null,
    DateTimeOffset? AcknowledgedAt = null,
    string? Version = null);

public sealed record ReviewCycleDto(
    Guid Id,
    string Name,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly SelfAssessmentDueOn,
    DateOnly ManagerReviewDueOn,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string Version);

public sealed record ReviewCycleInput(
    string Name,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly SelfAssessmentDueOn,
    DateOnly ManagerReviewDueOn);

/// <summary>The supplied version no longer matches the stored row. Maps to 409.</summary>
public class PerformanceVersionConflictException : InvalidStateTransitionException
{
    public PerformanceVersionConflictException(string entity, Guid id)
        : base($"{entity} '{id}' was changed by someone else; reload it and retry.") { }
}

/// <summary>The employee already has a review in this cycle. Maps to 409.</summary>
public class DuplicateReviewCycleException : InvalidStateTransitionException
{
    public DuplicateReviewCycleException(Guid employeeId, Guid cycleId)
        : base($"Employee '{employeeId}' already has a review in cycle '{cycleId}'.") { }
}

/// <summary>A review cycle with this name already exists, or the cycle is still referenced. Maps to 409.</summary>
public class ReviewCycleConflictException : InvalidStateTransitionException
{
    public ReviewCycleConflictException(string message) : base(message) { }
}

/// <summary>Goal or review input violates a business rule.</summary>
public class InvalidPerformanceException : PeopleHubDomainException
{
    public InvalidPerformanceException(string message) : base(message) { }
}

/// <summary>The actor may not see or change this employee's performance data. Maps to 403.</summary>
public class PerformanceAccessDeniedException : UnauthorizedAccessException
{
    public PerformanceAccessDeniedException(Guid actorId, string action)
        : base($"Employee '{actorId}' is not allowed to {action}.") { }
}

/// <summary>A finalized review can no longer be edited. Maps to 409.</summary>
public class ReviewFinalizedException : InvalidStateTransitionException
{
    public ReviewFinalizedException(Guid reviewId, ReviewStatus status)
        : base($"Review '{reviewId}' is {status} and can no longer be changed.") { }
}

/// <summary>The employee already has a review overlapping the period. Maps to 409.</summary>
public class DuplicateReviewPeriodException : InvalidStateTransitionException
{
    public DuplicateReviewPeriodException(Guid employeeId, DateOnly start, DateOnly end)
        : base($"Employee '{employeeId}' already has a review overlapping {start:yyyy-MM-dd} to {end:yyyy-MM-dd}.") { }
}
