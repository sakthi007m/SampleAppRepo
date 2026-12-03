using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Workflows;

public sealed record WorkflowStepInput(WorkflowApproverType ApproverType, string? ApproverRoleName, Guid? ApproverEmployeeId, decimal? MinAmount);

public sealed record DefineWorkflowRequest(WorkflowModuleType ModuleType, string Name, IReadOnlyList<WorkflowStepInput> Steps);

public sealed record WorkflowStepDto(Guid Id, int StepOrder, WorkflowApproverType ApproverType, string? ApproverRoleName, Guid? ApproverEmployeeId, decimal? MinAmount);

public sealed record WorkflowDefinitionDto(Guid Id, WorkflowModuleType ModuleType, string Name, bool IsActive, IReadOnlyList<WorkflowStepDto> Steps);

public sealed record WorkflowStepInstanceDto(Guid Id, int StepOrder, WorkflowStepStatus Status, Guid? ActedById, DateTimeOffset? ActedAt);

public sealed record WorkflowInstanceDto(
    Guid Id, WorkflowModuleType ModuleType, Guid SubjectId, WorkflowInstanceStatus Status, int CurrentStepOrder,
    IReadOnlyList<WorkflowStepInstanceDto> Steps);

/// <summary>A workflow step's configuration is invalid (e.g. Role approver with no role name).</summary>
public class InvalidWorkflowDefinitionException : PeopleHubDomainException
{
    public InvalidWorkflowDefinitionException(string message) : base(message) { }
}

/// <summary>The actor is not the approver for the workflow instance's current step (maps to 403).</summary>
public class WorkflowApproverMismatchException : UnauthorizedAccessException
{
    public WorkflowApproverMismatchException(Guid workflowInstanceId, Guid actorEmployeeId)
        : base($"Employee '{actorEmployeeId}' is not the approver for the current step of workflow instance '{workflowInstanceId}'.")
    {
    }
}

/// <summary>The workflow instance is already Approved or Rejected (maps to 409).</summary>
public class WorkflowAlreadyClosedException : InvalidStateTransitionException
{
    public WorkflowAlreadyClosedException(Guid workflowInstanceId)
        : base($"Workflow instance '{workflowInstanceId}' is already closed.") { }
}
