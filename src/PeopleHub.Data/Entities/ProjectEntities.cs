namespace PeopleHub.Data.Entities;

public class Project : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public decimal Budget { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Planned;
    public Guid ManagerId { get; set; }
}

public class ProjectAssignment : AuditableEntity
{
    public Guid ProjectId { get; set; }
    public Guid EmployeeId { get; set; }
    public string? Role { get; set; }
    public decimal AllocationPercent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

/// <summary>Named ProjectTask to avoid clashing with System.Threading.Tasks.Task; table is "tasks".</summary>
public class ProjectTask : AuditableEntity, IVersioned
{
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? AssigneeId { get; set; }
    public WorkItemStatus Status { get; set; } = WorkItemStatus.Todo;
    public DateOnly? DueDate { get; set; }
    public decimal EstimatedHours { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public int ProgressPercent { get; set; }
    public uint Version { get; set; }
}

public class Timesheet : AuditableEntity, IVersioned
{
    public Guid EmployeeId { get; set; }
    public DateOnly WeekStartDate { get; set; }
    public TimesheetStatus Status { get; set; } = TimesheetStatus.Draft;
    public DateTimeOffset? SubmittedAt { get; set; }

    /// <summary>Time of the first submission; unchanged by later resubmits.</summary>
    public DateTimeOffset? FirstSubmittedAt { get; set; }
    public Guid? ApprovedById { get; set; }
    public Guid? RejectedById { get; set; }
    public string? RejectionReason { get; set; }
    public uint Version { get; set; }
}

public class TimesheetEntry : AuditableEntity
{
    public Guid TimesheetId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? TaskId { get; set; }
    public DateOnly WorkDate { get; set; }
    public decimal Hours { get; set; }
    public string? Notes { get; set; }
}
