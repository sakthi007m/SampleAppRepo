namespace PeopleHub.Data.Entities;

/// <summary>A named, ordered approval chain for one module (Leave, Expense, Payroll,
/// Recruitment). At most one active definition per (tenant, module type) - IWorkflowEngine
/// deactivates the previous one when a new one is defined.</summary>
public class WorkflowDefinition : AuditableEntity
{
    public WorkflowModuleType ModuleType { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

/// <summary>One step in a WorkflowDefinition's chain, in StepOrder. A step whose MinAmount is set
/// only applies when the request amount meets or exceeds it (e.g. "expenses over $500 also need
/// a Manager"); null MinAmount means the step always applies.</summary>
public class WorkflowStep : Entity
{
    public Guid WorkflowDefinitionId { get; set; }
    public int StepOrder { get; set; }
    public WorkflowApproverType ApproverType { get; set; }

    /// <summary>Required when ApproverType is Role.</summary>
    public string? ApproverRoleName { get; set; }

    /// <summary>Required when ApproverType is SpecificEmployee.</summary>
    public Guid? ApproverEmployeeId { get; set; }

    public decimal? MinAmount { get; set; }
}

/// <summary>One request (a LeaveRequest, Expense, etc.) going through its module's active
/// workflow. SubjectId is that request's id; there are no FK/navigation to the subject tables
/// since one workflow engine serves every module.</summary>
public class WorkflowInstance : AuditableEntity
{
    public Guid WorkflowDefinitionId { get; set; }
    public WorkflowModuleType ModuleType { get; set; }
    public Guid SubjectId { get; set; }
    public WorkflowInstanceStatus Status { get; set; } = WorkflowInstanceStatus.Pending;
    public int CurrentStepOrder { get; set; }
}

/// <summary>One step's outcome within a WorkflowInstance.</summary>
public class WorkflowStepInstance : Entity
{
    public Guid WorkflowInstanceId { get; set; }
    public Guid WorkflowStepId { get; set; }
    public int StepOrder { get; set; }
    public WorkflowStepStatus Status { get; set; } = WorkflowStepStatus.Pending;
    public Guid? ActedById { get; set; }
    public DateTimeOffset? ActedAt { get; set; }
}
