using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.Budget).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => x.Status);

        builder.ForeignKey<Project, Employee>(x => x.ManagerId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_projects_dates", "end_date IS NULL OR end_date >= start_date");
            t.HasCheckConstraint("ck_projects_budget_nonnegative", "budget >= 0");
        });
    }
}

public sealed class ProjectAssignmentConfiguration : IEntityTypeConfiguration<ProjectAssignment>
{
    public void Configure(EntityTypeBuilder<ProjectAssignment> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Role).HasMaxLength(100);
        builder.Property(x => x.AllocationPercent).HasColumnType(SqlTypes.Rate);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.ProjectId, x.EmployeeId }).IsUnique();

        builder.ForeignKey<ProjectAssignment, Project>(x => x.ProjectId);
        builder.ForeignKey<ProjectAssignment, Employee>(x => x.EmployeeId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_project_assignments_dates", "end_date IS NULL OR end_date >= start_date");
            t.HasCheckConstraint("ck_project_assignments_allocation", "allocation_percent >= 0 AND allocation_percent <= 100");
        });
    }
}

public sealed class ProjectTaskConfiguration : IEntityTypeConfiguration<ProjectTask>
{
    public void Configure(EntityTypeBuilder<ProjectTask> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.EstimatedHours).HasColumnType(SqlTypes.Hours);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.ConfigureVersion();
        builder.StringEnum(x => x.Status);
        builder.StringEnum(x => x.Priority);
        // ValueGeneratedNever so an explicit Low (the enum's CLR default) is written instead of the database default.
        builder.Property(x => x.Priority).HasDefaultValue(TaskPriority.Medium).ValueGeneratedNever();

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.ProjectId, x.Status });
        builder.HasIndex(x => new { x.AssigneeId, x.Status });
        builder.HasIndex(x => x.DueDate);

        builder.ForeignKey<ProjectTask, Project>(x => x.ProjectId);
        builder.ForeignKey<ProjectTask, Employee>(x => x.AssigneeId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_tasks_estimated_hours_nonnegative", "estimated_hours >= 0");
            t.HasCheckConstraint("ck_tasks_progress", "progress_percent >= 0 AND progress_percent <= 100");
        });
    }
}

public sealed class TimesheetConfiguration : IEntityTypeConfiguration<Timesheet>
{
    public void Configure(EntityTypeBuilder<Timesheet> builder)
    {
        builder.ConfigureBase();
        builder.ConfigureVersion();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.EmployeeId, x.WeekStartDate }).IsUnique();

        builder.ForeignKey<Timesheet, Employee>(x => x.EmployeeId);
        builder.ForeignKey<Timesheet, Employee>(x => x.ApprovedById);
        builder.ForeignKey<Timesheet, Employee>(x => x.RejectedById);
        builder.Property(x => x.RejectionReason).HasMaxLength(1000);
    }
}

public sealed class TimesheetEntryConfiguration : IEntityTypeConfiguration<TimesheetEntry>
{
    public void Configure(EntityTypeBuilder<TimesheetEntry> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Hours).HasColumnType(SqlTypes.Hours);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.TimesheetId, x.WorkDate });

        // One entry per (sheet, project, task, day); a null task_id needs its own partial index on both providers.
        builder.HasIndex(x => new { x.TimesheetId, x.ProjectId, x.WorkDate })
            .IsUnique()
            .HasDatabaseName("ux_timesheet_entries_no_task")
            .HasFilter("\"task_id\" IS NULL");
        builder.HasIndex(x => new { x.TimesheetId, x.ProjectId, x.TaskId, x.WorkDate })
            .IsUnique()
            .HasDatabaseName("ux_timesheet_entries_task")
            .HasFilter("\"task_id\" IS NOT NULL");

        builder.ForeignKey<TimesheetEntry, Timesheet>(x => x.TimesheetId);
        builder.ForeignKey<TimesheetEntry, Project>(x => x.ProjectId);
        builder.ForeignKey<TimesheetEntry, ProjectTask>(x => x.TaskId);

        builder.ToTable(t => t.HasCheckConstraint("ck_timesheet_entries_hours", "hours > 0 AND hours <= 24"));
    }
}
