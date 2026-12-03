using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class ProjectTaskCommentConfiguration : IEntityTypeConfiguration<ProjectTaskComment>
{
    public void Configure(EntityTypeBuilder<ProjectTaskComment> builder)
    {
        builder.ToTable("task_comments");
        builder.ConfigureBase();
        builder.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.TaskId);

        builder.ForeignKey<ProjectTaskComment, ProjectTask>(x => x.TaskId);
        builder.ForeignKey<ProjectTaskComment, Employee>(x => x.AuthorId);
    }
}

public sealed class ProjectTaskActivityConfiguration : IEntityTypeConfiguration<ProjectTaskActivity>
{
    public void Configure(EntityTypeBuilder<ProjectTaskActivity> builder)
    {
        builder.ToTable("task_activities");
        builder.ConfigureBase();
        builder.Property(x => x.Action).HasMaxLength(50).IsRequired();
        builder.Property(x => x.OldValue).HasMaxLength(500);
        builder.Property(x => x.NewValue).HasMaxLength(500);

        builder.HasIndex(x => new { x.TaskId, x.CreatedAt });

        builder.ForeignKey<ProjectTaskActivity, ProjectTask>(x => x.TaskId);
        builder.ForeignKey<ProjectTaskActivity, Employee>(x => x.ActorId);
    }
}

public sealed class ExpenseApprovalEventConfiguration : IEntityTypeConfiguration<ExpenseApprovalEvent>
{
    public void Configure(EntityTypeBuilder<ExpenseApprovalEvent> builder)
    {
        builder.ToTable("expense_approval_events");
        builder.ConfigureBase();
        builder.Property(x => x.Action).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500);

        builder.HasIndex(x => new { x.ExpenseId, x.CreatedAt });

        builder.ForeignKey<ExpenseApprovalEvent, Expense>(x => x.ExpenseId);
        builder.ForeignKey<ExpenseApprovalEvent, Employee>(x => x.ActorId);
    }
}

public sealed class ExpenseIdempotencyKeyConfiguration : IEntityTypeConfiguration<ExpenseIdempotencyKey>
{
    public void Configure(EntityTypeBuilder<ExpenseIdempotencyKey> builder)
    {
        builder.ToTable("expense_idempotency_keys");
        builder.ConfigureBase();
        builder.Property(x => x.Key).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Operation).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => new { x.ExpenseId, x.Key, x.Operation }).IsUnique();

        builder.ForeignKey<ExpenseIdempotencyKey, Expense>(x => x.ExpenseId);
    }
}

public sealed class ReviewCycleConfiguration : IEntityTypeConfiguration<ReviewCycle>
{
    public void Configure(EntityTypeBuilder<ReviewCycle> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();

        builder.ToTable(t => t.HasCheckConstraint("ck_review_cycles_dates",
            "period_end >= period_start AND self_assessment_due_on >= period_start AND manager_review_due_on >= self_assessment_due_on"));
    }
}

public sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Type).HasMaxLength(100).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.EmployeeId, x.Type }).IsUnique();

        builder.ForeignKey<NotificationPreference, Employee>(x => x.EmployeeId);
    }
}

public sealed class AttendanceCorrectionRequestConfiguration : IEntityTypeConfiguration<AttendanceCorrectionRequest>
{
    public void Configure(EntityTypeBuilder<AttendanceCorrectionRequest> builder)
    {
        builder.ToTable("attendance_corrections");
        builder.ConfigureBase();
        builder.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.ReviewNote).HasMaxLength(1000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.EmployeeId, x.Date });

        builder.ForeignKey<AttendanceCorrectionRequest, Employee>(x => x.EmployeeId);
        builder.ForeignKey<AttendanceCorrectionRequest, Employee>(x => x.ReviewerId);
        builder.ForeignKey<AttendanceCorrectionRequest, AttendanceRecord>(x => x.AttendanceRecordId);

        builder.ToTable(t => t.HasCheckConstraint("ck_attendance_corrections_times",
            "requested_check_in IS NOT NULL OR requested_check_out IS NOT NULL"));
    }
}

public sealed class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
    public void Configure(EntityTypeBuilder<Holiday> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Location).HasMaxLength(100);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Date }).IsUnique();
    }
}

public sealed class ShiftPatternConfiguration : IEntityTypeConfiguration<ShiftPattern>
{
    public void Configure(EntityTypeBuilder<ShiftPattern> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("ck_shift_patterns_grace_nonnegative", "grace_minutes >= 0"));
    }
}

public sealed class EmployeeShiftAssignmentConfiguration : IEntityTypeConfiguration<EmployeeShiftAssignment>
{
    public void Configure(EntityTypeBuilder<EmployeeShiftAssignment> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.EmployeeId, x.EffectiveFrom });

        builder.ForeignKey<EmployeeShiftAssignment, Employee>(x => x.EmployeeId);
        builder.ForeignKey<EmployeeShiftAssignment, ShiftPattern>(x => x.ShiftPatternId);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_employee_shift_assignments_dates", "effective_to IS NULL OR effective_to >= effective_from"));
    }
}

public sealed class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Salary).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.JobApplicationId, x.Status });

        builder.ForeignKey<Offer, JobApplication>(x => x.JobApplicationId);

        builder.ToTable(t => t.HasCheckConstraint("ck_offers_salary_nonnegative", "salary >= 0"));
    }
}

public sealed class OnboardingChecklistConfiguration : IEntityTypeConfiguration<OnboardingChecklist>
{
    public void Configure(EntityTypeBuilder<OnboardingChecklist> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.EmployeeId);

        builder.ForeignKey<OnboardingChecklist, Employee>(x => x.EmployeeId);
        builder.ForeignKey<OnboardingChecklist, JobApplication>(x => x.JobApplicationId);
    }
}

public sealed class OnboardingTaskConfiguration : IEntityTypeConfiguration<OnboardingTask>
{
    public void Configure(EntityTypeBuilder<OnboardingTask> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.ChecklistId, x.Status });
        builder.HasIndex(x => x.AssigneeId);

        builder.ForeignKey<OnboardingTask, OnboardingChecklist>(x => x.ChecklistId);
        builder.ForeignKey<OnboardingTask, Employee>(x => x.AssigneeId);
    }
}

public sealed class OffboardingChecklistConfiguration : IEntityTypeConfiguration<OffboardingChecklist>
{
    public void Configure(EntityTypeBuilder<OffboardingChecklist> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.EmployeeId);

        builder.ForeignKey<OffboardingChecklist, Employee>(x => x.EmployeeId);
    }
}

public sealed class OffboardingTaskConfiguration : IEntityTypeConfiguration<OffboardingTask>
{
    public void Configure(EntityTypeBuilder<OffboardingTask> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.ChecklistId, x.Status });
        builder.HasIndex(x => x.AssigneeId);

        builder.ForeignKey<OffboardingTask, OffboardingChecklist>(x => x.ChecklistId);
        builder.ForeignKey<OffboardingTask, Employee>(x => x.AssigneeId);
    }
}

public sealed class PersonDocumentConfiguration : IEntityTypeConfiguration<PersonDocument>
{
    public void Configure(EntityTypeBuilder<PersonDocument> builder)
    {
        builder.ToTable("person_documents");
        builder.ConfigureBase();
        builder.Property(x => x.DocumentType).HasMaxLength(50).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.StorageReference).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.CandidateId);
        builder.HasIndex(x => x.EmployeeId);

        builder.ForeignKey<PersonDocument, Candidate>(x => x.CandidateId);
        builder.ForeignKey<PersonDocument, Employee>(x => x.EmployeeId);
        builder.ForeignKey<PersonDocument, Employee>(x => x.UploadedById);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_person_documents_owner",
                "(candidate_id IS NOT NULL AND employee_id IS NULL) OR (candidate_id IS NULL AND employee_id IS NOT NULL)");
            t.HasCheckConstraint("ck_person_documents_size", "size_bytes IS NULL OR size_bytes >= 0");
        });
    }
}
