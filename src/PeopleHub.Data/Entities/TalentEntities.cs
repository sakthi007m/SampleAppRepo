namespace PeopleHub.Data.Entities;

public class PerformanceReview : AuditableEntity, IVersioned
{
    public Guid EmployeeId { get; set; }
    public Guid ReviewerId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal? Rating { get; set; }
    public string? Comments { get; set; }
    public ReviewStatus Status { get; set; } = ReviewStatus.Draft;
    public Guid? CycleId { get; set; }
    public string? SelfAssessment { get; set; }
    public DateTimeOffset? SelfAssessedAt { get; set; }
    public string? ManagerFeedback { get; set; }
    public DateTimeOffset? FinalizedAt { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public uint Version { get; set; }
}

public class Goal : AuditableEntity, IVersioned
{
    public Guid EmployeeId { get; set; }
    public Guid? ReviewId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly? DueDate { get; set; }
    public decimal ProgressPercent { get; set; }
    public GoalStatus Status { get; set; } = GoalStatus.NotStarted;
    public uint Version { get; set; }
}

public class JobOpening : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid DepartmentId { get; set; }
    public Guid? DesignationId { get; set; }
    public int Positions { get; set; } = 1;
    public DateOnly OpenedOn { get; set; }
    public DateOnly? ClosedOn { get; set; }
    public JobOpeningStatus Status { get; set; } = JobOpeningStatus.Draft;
}

public class Candidate : AuditableEntity
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? ResumeUrl { get; set; }
}

public class JobApplication : AuditableEntity
{
    public Guid JobOpeningId { get; set; }
    public Guid CandidateId { get; set; }
    public DateTimeOffset AppliedAt { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Applied;

    /// <summary>Set when a hired application is converted into an employee.</summary>
    public Guid? EmployeeId { get; set; }
}

public class Interview : AuditableEntity
{
    public Guid JobApplicationId { get; set; }
    public Guid InterviewerId { get; set; }
    public DateTimeOffset ScheduledAt { get; set; }
    public InterviewStatus Status { get; set; } = InterviewStatus.Scheduled;
    public int DurationMinutes { get; set; } = 60;
    public int? Score { get; set; }
    public string? Feedback { get; set; }
}
