using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class WorkflowDefinitionConfiguration : IEntityTypeConfiguration<WorkflowDefinition>
{
    public void Configure(EntityTypeBuilder<WorkflowDefinition> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.ModuleType);

        builder.HasIndex(x => new { x.TenantId, x.ModuleType, x.IsActive });
    }
}

public sealed class WorkflowStepConfiguration : IEntityTypeConfiguration<WorkflowStep>
{
    public void Configure(EntityTypeBuilder<WorkflowStep> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.ApproverRoleName).HasMaxLength(100);
        builder.StringEnum(x => x.ApproverType);

        builder.HasIndex(x => new { x.WorkflowDefinitionId, x.StepOrder }).IsUnique();

        builder.ForeignKey<WorkflowStep, WorkflowDefinition>(x => x.WorkflowDefinitionId);
        builder.ForeignKey<WorkflowStep, Employee>(x => x.ApproverEmployeeId);

        builder.ToTable(t => t.HasCheckConstraint("ck_workflow_steps_order_positive", "step_order > 0"));
    }
}

public sealed class WorkflowInstanceConfiguration : IEntityTypeConfiguration<WorkflowInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowInstance> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.ModuleType);
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.ModuleType, x.SubjectId });

        builder.ForeignKey<WorkflowInstance, WorkflowDefinition>(x => x.WorkflowDefinitionId);
    }
}

public sealed class WorkflowStepInstanceConfiguration : IEntityTypeConfiguration<WorkflowStepInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowStepInstance> builder)
    {
        builder.ConfigureBase();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.WorkflowInstanceId, x.StepOrder }).IsUnique();

        builder.ForeignKey<WorkflowStepInstance, WorkflowInstance>(x => x.WorkflowInstanceId);
        builder.ForeignKey<WorkflowStepInstance, WorkflowStep>(x => x.WorkflowStepId);
        builder.ForeignKey<WorkflowStepInstance, Employee>(x => x.ActedById);
    }
}
