namespace PeopleHub.Data.Entities;

public class ProjectTaskComment : AuditableEntity
{
    public Guid TaskId { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
}

/// <summary>Append-only task history (StatusChanged, Reassigned, Updated).</summary>
public class ProjectTaskActivity : Entity
{
    public Guid TaskId { get; set; }
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
}

/// <summary>Append-only approval trail: Submitted, Approved, Rejected (with reason), Reimbursed.</summary>
public class ExpenseApprovalEvent : Entity
{
    public Guid ExpenseId { get; set; }
    public Guid ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Reason { get; set; }
}

/// <summary>Unique (expense_id, key, operation) makes a replayed operation a plain index lookup.</summary>
public class ExpenseIdempotencyKey : Entity
{
    public Guid ExpenseId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
}

public class ReviewCycle : AuditableEntity, IVersioned
{
    public string Name { get; set; } = string.Empty;
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public DateOnly SelfAssessmentDueOn { get; set; }
    public DateOnly ManagerReviewDueOn { get; set; }
}

public class NotificationPreference : AuditableEntity
{
    public Guid EmployeeId { get; set; }

    /// <summary>Notification type prefix, for example "expense."; "*" is the default.</summary>
    public string Type { get; set; } = string.Empty;
    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; }
    public bool PushEnabled { get; set; }
}

/// <summary>Employee-submitted request to change a day's check-in/out; applied to the attendance record on approval.</summary>
public class AttendanceCorrectionRequest : AuditableEntity
{
    /// <summary>The requester, whose attendance is being corrected.</summary>
    public Guid EmployeeId { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public DateOnly Date { get; set; }
    public DateTimeOffset? RequestedCheckIn { get; set; }
    public DateTimeOffset? RequestedCheckOut { get; set; }
    public string Reason { get; set; } = string.Empty;
    public AttendanceCorrectionStatus Status { get; set; } = AttendanceCorrectionStatus.Pending;
    public Guid? ReviewerId { get; set; }
    public string? ReviewNote { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}

public class Holiday : AuditableEntity
{
    public DateOnly Date { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional office or region the holiday applies to; null means everyone.</summary>
    public string? Location { get; set; }
}

/// <summary>A named shift (e.g. "Day Shift 9-5"); tenants define their own instead of one fixed
/// shift baked into the attendance rules.</summary>
public class ShiftPattern : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    /// <summary>Minutes after StartTime before a check-in counts as late.</summary>
    public int GraceMinutes { get; set; }
}

/// <summary>Which shift an employee is on, for a date range (open-ended if EffectiveTo is null).</summary>
public class EmployeeShiftAssignment : AuditableEntity
{
    public Guid EmployeeId { get; set; }
    public Guid ShiftPatternId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

/// <summary>Tenant-defined leave accrual/carry-forward rule for one leave type, optionally narrowed
/// to one designation (null = the default policy for that leave type).</summary>
public class LeavePolicy : AuditableEntity
{
    public Guid LeaveTypeId { get; set; }
    public Guid? DesignationId { get; set; }
    public decimal AccrualDaysPerYear { get; set; }
    public decimal MaxCarryForwardDays { get; set; }
    public decimal MaxBalanceDays { get; set; }
}

public class Offer : AuditableEntity
{
    public Guid JobApplicationId { get; set; }
    public decimal Salary { get; set; }
    public string Currency { get; set; } = "USD";
    public DateOnly StartDate { get; set; }
    public DateOnly ExpiresOn { get; set; }
    public OfferStatus Status { get; set; } = OfferStatus.Draft;
}

public class OnboardingChecklist : AuditableEntity
{
    public Guid EmployeeId { get; set; }
    public Guid? JobApplicationId { get; set; }
    public string Title { get; set; } = string.Empty;
}

public class OnboardingTask : AuditableEntity
{
    public Guid ChecklistId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? AssigneeId { get; set; }
    public DateOnly? DueDate { get; set; }
    public OnboardingTaskStatus Status { get; set; } = OnboardingTaskStatus.Pending;
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>Mirrors OnboardingChecklist; auto-created when an employee's TerminationDate is set.</summary>
public class OffboardingChecklist : AuditableEntity
{
    public Guid EmployeeId { get; set; }
    public string Title { get; set; } = string.Empty;
}

/// <summary>Mirrors OnboardingTask; reuses OnboardingTaskStatus.</summary>
public class OffboardingTask : AuditableEntity
{
    public Guid ChecklistId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? AssigneeId { get; set; }
    public DateOnly? DueDate { get; set; }
    public OnboardingTaskStatus Status { get; set; } = OnboardingTaskStatus.Pending;
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>Document metadata for exactly one of a candidate or an employee; the file itself lives in external storage.</summary>
public class PersonDocument : AuditableEntity
{
    public Guid? CandidateId { get; set; }
    public Guid? EmployeeId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string StorageReference { get; set; } = string.Empty;
    public string? ContentType { get; set; }
    public long? SizeBytes { get; set; }
    public Guid? UploadedById { get; set; }
}
