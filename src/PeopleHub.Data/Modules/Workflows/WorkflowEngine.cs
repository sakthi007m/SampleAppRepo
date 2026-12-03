using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Workflows;

/// <summary>
/// Generic, tenant-configurable multi-step approval chain, usable by any module (Leave, Expense,
/// Payroll, Recruitment). Not yet called by those modules' services, which still use their
/// original single-approver checks - this is the engine and its schema, built and tested in
/// isolation, so wiring a module into it later is a call-site change, not new infrastructure.
/// </summary>
public interface IWorkflowEngine
{
    Task<WorkflowDefinitionDto> DefineAsync(DefineWorkflowRequest request, CancellationToken ct = default);
    Task<WorkflowDefinitionDto?> GetActiveDefinitionAsync(WorkflowModuleType moduleType, CancellationToken ct = default);
    Task<IReadOnlyList<WorkflowDefinitionDto>> ListDefinitionsAsync(WorkflowModuleType? moduleType = null, CancellationToken ct = default);

    /// <summary>Starts an instance against the module's active definition. Returns null if the
    /// tenant has not configured a workflow for that module - callers treat that as "no workflow
    /// enforced" rather than an error.</summary>
    Task<WorkflowInstanceDto?> StartAsync(WorkflowModuleType moduleType, Guid subjectId, decimal? amount, CancellationToken ct = default);

    Task<WorkflowInstanceDto> GetInstanceAsync(Guid id, CancellationToken ct = default);
    Task<WorkflowInstanceDto?> GetActiveInstanceAsync(WorkflowModuleType moduleType, Guid subjectId, CancellationToken ct = default);

    /// <summary>Approves or rejects the current step. Advances to the next applicable step on
    /// approval, or closes the instance as Approved/Rejected when there are none left.</summary>
    Task<WorkflowInstanceDto> AdvanceAsync(Guid workflowInstanceId, Guid actorEmployeeId, bool approve, CancellationToken ct = default);
}

public sealed class WorkflowEngine : IWorkflowEngine
{
    private readonly PeopleHubDbContext _db;

    public WorkflowEngine(PeopleHubDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<WorkflowDefinitionDto> DefineAsync(DefineWorkflowRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100)
        {
            throw new InvalidWorkflowDefinitionException("Workflow name is required and may be at most 100 characters.");
        }
        if (request.Steps is null || request.Steps.Count == 0)
        {
            throw new InvalidWorkflowDefinitionException("A workflow needs at least one step.");
        }
        foreach (var step in request.Steps)
        {
            if (step.ApproverType == WorkflowApproverType.Role && string.IsNullOrWhiteSpace(step.ApproverRoleName))
            {
                throw new InvalidWorkflowDefinitionException("A Role-approver step needs approverRoleName.");
            }
            if (step.ApproverType == WorkflowApproverType.SpecificEmployee && step.ApproverEmployeeId is null)
            {
                throw new InvalidWorkflowDefinitionException("A SpecificEmployee-approver step needs approverEmployeeId.");
            }
            if (step.MinAmount is < 0)
            {
                throw new InvalidWorkflowDefinitionException("minAmount must be zero or greater.");
            }
        }

        // Only one active definition per module type: deactivate whatever was active before.
        List<WorkflowDefinition> previouslyActive = await _db.WorkflowDefinitions
            .Where(d => d.ModuleType == request.ModuleType && d.IsActive)
            .ToListAsync(ct);
        foreach (var old in previouslyActive)
        {
            old.IsActive = false;
        }

        var definition = new WorkflowDefinition { ModuleType = request.ModuleType, Name = request.Name.Trim(), IsActive = true };
        _db.WorkflowDefinitions.Add(definition);

        var steps = new List<WorkflowStep>();
        int order = 1;
        foreach (var step in request.Steps)
        {
            var entity = new WorkflowStep
            {
                WorkflowDefinitionId = definition.Id,
                StepOrder = order++,
                ApproverType = step.ApproverType,
                ApproverRoleName = step.ApproverType == WorkflowApproverType.Role ? step.ApproverRoleName!.Trim() : null,
                ApproverEmployeeId = step.ApproverType == WorkflowApproverType.SpecificEmployee ? step.ApproverEmployeeId : null,
                MinAmount = step.MinAmount,
            };
            steps.Add(entity);
            _db.WorkflowSteps.Add(entity);
        }

        await _db.SaveChangesAsync(ct);
        return ToDto(definition, steps);
    }

    public async Task<WorkflowDefinitionDto?> GetActiveDefinitionAsync(WorkflowModuleType moduleType, CancellationToken ct = default)
    {
        WorkflowDefinition? definition = await _db.WorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.ModuleType == moduleType && d.IsActive, ct);
        if (definition is null)
        {
            return null;
        }
        List<WorkflowStep> steps = await _db.WorkflowSteps.AsNoTracking()
            .Where(s => s.WorkflowDefinitionId == definition.Id).OrderBy(s => s.StepOrder).ToListAsync(ct);
        return ToDto(definition, steps);
    }

    public async Task<IReadOnlyList<WorkflowDefinitionDto>> ListDefinitionsAsync(
        WorkflowModuleType? moduleType = null, CancellationToken ct = default)
    {
        IQueryable<WorkflowDefinition> query = _db.WorkflowDefinitions.AsNoTracking();
        if (moduleType is WorkflowModuleType type)
        {
            query = query.Where(d => d.ModuleType == type);
        }
        List<WorkflowDefinition> definitions = await query.OrderBy(d => d.ModuleType).ThenByDescending(d => d.CreatedAt).ToListAsync(ct);
        List<Guid> definitionIds = definitions.Select(d => d.Id).ToList();
        ILookup<Guid, WorkflowStep> stepsByDefinition = (await _db.WorkflowSteps.AsNoTracking()
            .Where(s => definitionIds.Contains(s.WorkflowDefinitionId))
            .OrderBy(s => s.StepOrder)
            .ToListAsync(ct))
            .ToLookup(s => s.WorkflowDefinitionId);
        return definitions.Select(d => ToDto(d, stepsByDefinition[d.Id].ToList())).ToList();
    }

    public async Task<WorkflowInstanceDto?> StartAsync(
        WorkflowModuleType moduleType, Guid subjectId, decimal? amount, CancellationToken ct = default)
    {
        WorkflowDefinition? definition = await _db.WorkflowDefinitions
            .FirstOrDefaultAsync(d => d.ModuleType == moduleType && d.IsActive, ct);
        if (definition is null)
        {
            return null;
        }

        List<WorkflowStep> steps = await _db.WorkflowSteps
            .Where(s => s.WorkflowDefinitionId == definition.Id)
            .Where(s => s.MinAmount == null || amount == null || s.MinAmount <= amount)
            .OrderBy(s => s.StepOrder)
            .ToListAsync(ct);
        if (steps.Count == 0)
        {
            throw new InvalidWorkflowDefinitionException(
                $"Workflow '{definition.Name}' has no step that applies to this request.");
        }

        var instance = new WorkflowInstance
        {
            WorkflowDefinitionId = definition.Id,
            ModuleType = moduleType,
            SubjectId = subjectId,
            Status = WorkflowInstanceStatus.Pending,
            CurrentStepOrder = steps[0].StepOrder,
        };
        _db.WorkflowInstances.Add(instance);

        var stepInstances = steps.Select(s => new WorkflowStepInstance
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = s.Id,
            StepOrder = s.StepOrder,
            Status = WorkflowStepStatus.Pending,
        }).ToList();
        _db.WorkflowStepInstances.AddRange(stepInstances);

        await _db.SaveChangesAsync(ct);
        return ToDto(instance, stepInstances);
    }

    public async Task<WorkflowInstanceDto> GetInstanceAsync(Guid id, CancellationToken ct = default)
    {
        WorkflowInstance instance = await _db.WorkflowInstances.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new EntityNotFoundException(nameof(WorkflowInstance), id);
        List<WorkflowStepInstance> steps = await _db.WorkflowStepInstances.AsNoTracking()
            .Where(s => s.WorkflowInstanceId == id).OrderBy(s => s.StepOrder).ToListAsync(ct);
        return ToDto(instance, steps);
    }

    public async Task<WorkflowInstanceDto?> GetActiveInstanceAsync(
        WorkflowModuleType moduleType, Guid subjectId, CancellationToken ct = default)
    {
        WorkflowInstance? instance = await _db.WorkflowInstances.AsNoTracking()
            .Where(i => i.ModuleType == moduleType && i.SubjectId == subjectId)
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (instance is null)
        {
            return null;
        }
        List<WorkflowStepInstance> steps = await _db.WorkflowStepInstances.AsNoTracking()
            .Where(s => s.WorkflowInstanceId == instance.Id).OrderBy(s => s.StepOrder).ToListAsync(ct);
        return ToDto(instance, steps);
    }

    public async Task<WorkflowInstanceDto> AdvanceAsync(
        Guid workflowInstanceId, Guid actorEmployeeId, bool approve, CancellationToken ct = default)
    {
        WorkflowInstance instance = await _db.WorkflowInstances.FirstOrDefaultAsync(i => i.Id == workflowInstanceId, ct)
            ?? throw new EntityNotFoundException(nameof(WorkflowInstance), workflowInstanceId);
        if (instance.Status != WorkflowInstanceStatus.Pending)
        {
            throw new WorkflowAlreadyClosedException(workflowInstanceId);
        }

        WorkflowStepInstance currentInstance = await _db.WorkflowStepInstances
            .FirstOrDefaultAsync(s => s.WorkflowInstanceId == workflowInstanceId && s.StepOrder == instance.CurrentStepOrder, ct)
            ?? throw new InvalidOperationException("Workflow instance has no current step - data is inconsistent.");
        WorkflowStep step = await _db.WorkflowSteps.AsNoTracking().FirstAsync(s => s.Id == currentInstance.WorkflowStepId, ct);

        if (!await IsApproverAsync(step, actorEmployeeId, ct))
        {
            throw new WorkflowApproverMismatchException(workflowInstanceId, actorEmployeeId);
        }

        currentInstance.ActedById = actorEmployeeId;
        currentInstance.ActedAt = DateTimeOffset.UtcNow;

        if (!approve)
        {
            currentInstance.Status = WorkflowStepStatus.Rejected;
            instance.Status = WorkflowInstanceStatus.Rejected;
            await _db.SaveChangesAsync(ct);
            return ToDto(instance, await StepsAsync(workflowInstanceId, ct));
        }

        currentInstance.Status = WorkflowStepStatus.Approved;

        WorkflowStepInstance? next = await _db.WorkflowStepInstances
            .Where(s => s.WorkflowInstanceId == workflowInstanceId && s.StepOrder > instance.CurrentStepOrder)
            .OrderBy(s => s.StepOrder)
            .FirstOrDefaultAsync(ct);
        if (next is null)
        {
            instance.Status = WorkflowInstanceStatus.Approved;
        }
        else
        {
            instance.CurrentStepOrder = next.StepOrder;
        }

        await _db.SaveChangesAsync(ct);
        return ToDto(instance, await StepsAsync(workflowInstanceId, ct));
    }

    private async Task<List<WorkflowStepInstance>> StepsAsync(Guid workflowInstanceId, CancellationToken ct) =>
        await _db.WorkflowStepInstances.AsNoTracking()
            .Where(s => s.WorkflowInstanceId == workflowInstanceId).OrderBy(s => s.StepOrder).ToListAsync(ct);

    private async Task<bool> IsApproverAsync(WorkflowStep step, Guid actorEmployeeId, CancellationToken ct)
    {
        if (step.ApproverType == WorkflowApproverType.SpecificEmployee)
        {
            return step.ApproverEmployeeId == actorEmployeeId;
        }

        // Role approver: the actor must have a UserAccount in this tenant whose role matches.
        string? actorRoleName = await _db.UserAccounts.AsNoTracking()
            .Where(u => u.EmployeeId == actorEmployeeId)
            .Join(_db.Roles.AsNoTracking(), u => u.RoleId, r => r.Id, (u, r) => r.Name)
            .FirstOrDefaultAsync(ct);
        return actorRoleName is not null
            && string.Equals(actorRoleName, step.ApproverRoleName, StringComparison.OrdinalIgnoreCase);
    }

    private static WorkflowDefinitionDto ToDto(WorkflowDefinition d, IReadOnlyList<WorkflowStep> steps) => new(
        d.Id, d.ModuleType, d.Name, d.IsActive,
        steps.Select(s => new WorkflowStepDto(s.Id, s.StepOrder, s.ApproverType, s.ApproverRoleName, s.ApproverEmployeeId, s.MinAmount)).ToList());

    private static WorkflowInstanceDto ToDto(WorkflowInstance i, IReadOnlyList<WorkflowStepInstance> steps) => new(
        i.Id, i.ModuleType, i.SubjectId, i.Status, i.CurrentStepOrder,
        steps.Select(s => new WorkflowStepInstanceDto(s.Id, s.StepOrder, s.Status, s.ActedById, s.ActedAt)).ToList());
}
