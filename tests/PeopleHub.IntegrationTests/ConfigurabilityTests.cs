using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.CustomFields;
using PeopleHub.Data.Modules.Workflows;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

/// <summary>Service-level tests for the Phase 2 configurability capabilities: the workflow engine,
/// custom fields, leave policies and shift patterns. None of these are wired into the existing
/// Leave/Expense/Attendance flows yet (a deliberate scope cut - see docs/roadmap-and-risks.md), so
/// these tests exercise the new services directly rather than the existing approval endpoints.</summary>
public sealed class ConfigurabilityTests : DatabaseTestBase, IDisposable
{
    private readonly TestData _data;
    private readonly ServiceProvider _services;

    public ConfigurabilityTests(DatabaseFixture fixture) : base(fixture)
    {
        _data = new TestData(fixture);
        var collection = new ServiceCollection();
        collection.AddPeopleHubData(fixture.ConnectionString);
        _services = collection.BuildServiceProvider();
    }

    public void Dispose() => _services.Dispose();

    private T Resolve<T>() where T : notnull => _services.GetRequiredService<T>();

    [Fact]
    public async Task WorkflowEngine_AdvancesThroughMultipleSteps_ThenApproves()
    {
        var engine = Resolve<IWorkflowEngine>();
        var manager = await _data.AddEmployeeAsync();
        var admin = await _data.AddEmployeeAsync();

        var definition = await engine.DefineAsync(new DefineWorkflowRequest(
            WorkflowModuleType.Expense, "Two-step expense approval",
            new[]
            {
                new WorkflowStepInput(WorkflowApproverType.SpecificEmployee, null, manager.Id, null),
                new WorkflowStepInput(WorkflowApproverType.SpecificEmployee, null, admin.Id, null),
            }));
        definition.Steps.Should().HaveCount(2);

        var subjectId = Guid.NewGuid();
        var instance = await engine.StartAsync(WorkflowModuleType.Expense, subjectId, amount: 100m);
        instance.Should().NotBeNull();
        instance!.Status.Should().Be(WorkflowInstanceStatus.Pending);
        instance.CurrentStepOrder.Should().Be(1);

        // The admin (step 2's approver) cannot act on step 1.
        var mismatch = () => engine.AdvanceAsync(instance.Id, admin.Id, approve: true);
        await mismatch.Should().ThrowAsync<WorkflowApproverMismatchException>();

        var afterStep1 = await engine.AdvanceAsync(instance.Id, manager.Id, approve: true);
        afterStep1.Status.Should().Be(WorkflowInstanceStatus.Pending);
        afterStep1.CurrentStepOrder.Should().Be(2);
        afterStep1.Steps.Single(s => s.StepOrder == 1).Status.Should().Be(WorkflowStepStatus.Approved);

        var afterStep2 = await engine.AdvanceAsync(instance.Id, admin.Id, approve: true);
        afterStep2.Status.Should().Be(WorkflowInstanceStatus.Approved);
        afterStep2.Steps.Should().OnlyContain(s => s.Status == WorkflowStepStatus.Approved);

        var alreadyClosed = () => engine.AdvanceAsync(instance.Id, admin.Id, approve: true);
        await alreadyClosed.Should().ThrowAsync<WorkflowAlreadyClosedException>();
    }

    [Fact]
    public async Task WorkflowEngine_Rejection_ClosesTheInstance()
    {
        var engine = Resolve<IWorkflowEngine>();
        var approver = await _data.AddEmployeeAsync();

        await engine.DefineAsync(new DefineWorkflowRequest(
            WorkflowModuleType.Leave, "Single-step leave approval",
            new[] { new WorkflowStepInput(WorkflowApproverType.SpecificEmployee, null, approver.Id, null) }));

        var instance = await engine.StartAsync(WorkflowModuleType.Leave, Guid.NewGuid(), amount: null);
        instance.Should().NotBeNull();

        var rejected = await engine.AdvanceAsync(instance!.Id, approver.Id, approve: false);
        rejected.Status.Should().Be(WorkflowInstanceStatus.Rejected);
        rejected.Steps.Single().Status.Should().Be(WorkflowStepStatus.Rejected);
    }

    [Fact]
    public async Task WorkflowEngine_AmountThreshold_SkipsStepsThatDoNotApply()
    {
        var engine = Resolve<IWorkflowEngine>();
        var manager = await _data.AddEmployeeAsync();
        var admin = await _data.AddEmployeeAsync();

        await engine.DefineAsync(new DefineWorkflowRequest(
            WorkflowModuleType.Expense, "Tiered expense approval",
            new[]
            {
                new WorkflowStepInput(WorkflowApproverType.SpecificEmployee, null, manager.Id, MinAmount: null),
                new WorkflowStepInput(WorkflowApproverType.SpecificEmployee, null, admin.Id, MinAmount: 500m),
            }));

        // A small amount only needs the manager's step; the admin's >= 500 step is skipped entirely.
        var smallInstance = await engine.StartAsync(WorkflowModuleType.Expense, Guid.NewGuid(), amount: 50m);
        smallInstance!.Steps.Should().ContainSingle();
        var approved = await engine.AdvanceAsync(smallInstance.Id, manager.Id, approve: true);
        approved.Status.Should().Be(WorkflowInstanceStatus.Approved);

        // A large amount needs both steps.
        var largeInstance = await engine.StartAsync(WorkflowModuleType.Expense, Guid.NewGuid(), amount: 1000m);
        largeInstance!.Steps.Should().HaveCount(2);
    }

    [Fact]
    public async Task WorkflowEngine_NoActiveDefinition_StartReturnsNull()
    {
        var engine = Resolve<IWorkflowEngine>();
        var instance = await engine.StartAsync(WorkflowModuleType.Payroll, Guid.NewGuid(), amount: null);
        instance.Should().BeNull("a tenant that hasn't configured a workflow for this module sees no enforcement");
    }

    [Fact]
    public async Task CustomFields_DefineAndSetValue_RoundTrips_AndValidatesDataType()
    {
        var service = Resolve<ICustomFieldService>();
        var employee = await _data.AddEmployeeAsync();

        var field = await service.DefineAsync(new CustomFieldDefinitionInput(
            CustomFieldEntityType.Employee, "Shirt Size", CustomFieldDataType.Text, IsRequired: false));

        await service.SetValueAsync(field.Id, employee.Id, "Large");
        var values = await service.GetValuesAsync(CustomFieldEntityType.Employee, employee.Id);
        values.Single(v => v.FieldId == field.Id).Value.Should().Be("Large");

        var numberField = await service.DefineAsync(new CustomFieldDefinitionInput(
            CustomFieldEntityType.Employee, "Badge Number", CustomFieldDataType.Number, IsRequired: false));
        var invalid = () => service.SetValueAsync(numberField.Id, employee.Id, "not-a-number");
        await invalid.Should().ThrowAsync<InvalidCustomFieldValueException>();

        await service.SetValueAsync(numberField.Id, employee.Id, "42");
        (await service.GetValuesAsync(CustomFieldEntityType.Employee, employee.Id))
            .Single(v => v.FieldId == numberField.Id).Value.Should().Be("42");
    }

    [Fact]
    public async Task CustomFields_DuplicateNameForSameEntityType_Conflicts()
    {
        var service = Resolve<ICustomFieldService>();
        string name = "Unique Field " + Guid.NewGuid();
        await service.DefineAsync(new CustomFieldDefinitionInput(CustomFieldEntityType.Project, name, CustomFieldDataType.Text, false));

        var duplicate = () => service.DefineAsync(
            new CustomFieldDefinitionInput(CustomFieldEntityType.Project, name, CustomFieldDataType.Boolean, false));
        await duplicate.Should().ThrowAsync<DuplicateCustomFieldNameException>();
    }

    [Fact]
    public async Task LeavePolicy_DesignationSpecific_OverridesDefault()
    {
        var service = Resolve<ILeavePolicyService>();
        var leaveType = await _data.AddLeaveTypeAsync();
        var designation = await _data.AddDesignationAsync();

        await service.CreateAsync(new LeavePolicyInput(leaveType.Id, null, 20m, 5m, 30m));
        await service.CreateAsync(new LeavePolicyInput(leaveType.Id, designation.Id, 25m, 10m, 40m));

        var applicable = await service.GetApplicablePolicyAsync(leaveType.Id, designation.Id);
        applicable.Should().NotBeNull();
        applicable!.AccrualDaysPerYear.Should().Be(25m, "the designation-specific policy must win over the default");

        var otherDesignation = await _data.AddDesignationAsync();
        var fallsBackToDefault = await service.GetApplicablePolicyAsync(leaveType.Id, otherDesignation.Id);
        fallsBackToDefault!.AccrualDaysPerYear.Should().Be(20m, "a designation with no specific policy uses the default");
    }

    [Fact]
    public async Task LeavePolicy_DuplicateForSamePair_Conflicts()
    {
        var service = Resolve<ILeavePolicyService>();
        var leaveType = await _data.AddLeaveTypeAsync();

        await service.CreateAsync(new LeavePolicyInput(leaveType.Id, null, 20m, 5m, 30m));
        var duplicate = () => service.CreateAsync(new LeavePolicyInput(leaveType.Id, null, 18m, 5m, 30m));
        await duplicate.Should().ThrowAsync<DuplicateLeavePolicyException>();
    }

    [Fact]
    public async Task ShiftPatterns_Assign_AndResolveActiveAssignmentByDate()
    {
        var service = Resolve<PeopleHub.Data.Modules.Attendance.IShiftService>();
        var employee = await _data.AddEmployeeAsync();

        var pattern = await service.CreatePatternAsync(new PeopleHub.Data.Modules.Attendance.ShiftPatternInput(
            "Night Shift " + Guid.NewGuid(), new TimeOnly(22, 0), new TimeOnly(6, 0), GraceMinutes: 10));

        await service.AssignAsync(new PeopleHub.Data.Modules.Attendance.ShiftAssignmentInput(
            employee.Id, pattern.Id, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30)));

        var active = await service.GetActiveAssignmentAsync(employee.Id, new DateOnly(2026, 3, 15));
        active.Should().NotBeNull();
        active!.ShiftPatternId.Should().Be(pattern.Id);

        var outsideRange = await service.GetActiveAssignmentAsync(employee.Id, new DateOnly(2026, 8, 1));
        outsideRange.Should().BeNull();
    }
}
