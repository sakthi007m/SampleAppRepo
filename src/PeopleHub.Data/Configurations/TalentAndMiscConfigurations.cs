using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class JobOpeningConfiguration : IEntityTypeConfiguration<JobOpening>
{
    public void Configure(EntityTypeBuilder<JobOpening> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(8000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);

        builder.ForeignKey<JobOpening, Department>(x => x.DepartmentId);
        builder.ForeignKey<JobOpening, Designation>(x => x.DesignationId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_job_openings_dates", "closed_on IS NULL OR closed_on >= opened_on");
            t.HasCheckConstraint("ck_job_openings_positions", "positions > 0");
        });
    }
}

public sealed class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(320).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(30);
        builder.Property(x => x.ResumeUrl).HasMaxLength(2000);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.Email).IsUnique();
    }
}

public sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.JobOpeningId, x.CandidateId }).IsUnique();
        builder.HasIndex(x => x.EmployeeId);
        builder.ForeignKey<JobApplication, Employee>(x => x.EmployeeId);

        builder.ForeignKey<JobApplication, JobOpening>(x => x.JobOpeningId);
        builder.ForeignKey<JobApplication, Candidate>(x => x.CandidateId);
    }
}

public sealed class InterviewConfiguration : IEntityTypeConfiguration<Interview>
{
    public void Configure(EntityTypeBuilder<Interview> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Feedback).HasMaxLength(4000);
        builder.Property(x => x.DurationMinutes).HasDefaultValue(60).ValueGeneratedNever();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.InterviewerId, x.ScheduledAt });

        builder.ForeignKey<Interview, JobApplication>(x => x.JobApplicationId);
        builder.ForeignKey<Interview, Employee>(x => x.InterviewerId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_interviews_score", "score IS NULL OR (score >= 0 AND score <= 10)");
            t.HasCheckConstraint("ck_interviews_duration", "duration_minutes > 0");
        });
    }
}

public sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ConfigureBase();
        builder.ConfigureVersion();
        builder.Property(x => x.Category).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Amount).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        builder.Property(x => x.ReceiptReference).HasMaxLength(500);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.EmployeeId, x.ExpenseDate });

        builder.ForeignKey<Expense, Employee>(x => x.EmployeeId);
        builder.ForeignKey<Expense, Employee>(x => x.ApprovedById);
        builder.ForeignKey<Expense, Employee>(x => x.ReimbursedById);

        builder.ToTable(t => t.HasCheckConstraint("ck_expenses_amount_nonnegative", "amount >= 0"));
    }
}

public sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ConfigureBase();
        builder.ConfigureVersion();
        builder.Property(x => x.Tag).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(100);
        builder.Property(x => x.SerialNumber).HasMaxLength(100);
        builder.Property(x => x.PurchaseCost).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Tag).IsUnique();
        builder.HasIndex(x => x.Status);

        builder.ToTable(t => t.HasCheckConstraint("ck_assets_cost_nonnegative", "purchase_cost >= 0"));
    }
}

public sealed class AssetAssignmentConfiguration : IEntityTypeConfiguration<AssetAssignment>
{
    public void Configure(EntityTypeBuilder<AssetAssignment> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.EmployeeId, x.AssignedAt });
        builder.HasIndex(x => x.AssetId);
        builder.HasIndex(x => x.AssetId)
            .IsUnique()
            .HasDatabaseName("ux_asset_assignments_asset_open")
            .HasFilter("\"returned_at\" IS NULL");

        builder.ForeignKey<AssetAssignment, Asset>(x => x.AssetId);
        builder.ForeignKey<AssetAssignment, Employee>(x => x.EmployeeId);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_asset_assignments_dates", "returned_at IS NULL OR returned_at >= assigned_at"));
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Type).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(2000);
        builder.Property(x => x.Payload).HasColumnType(SqlTypes.Jsonb);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.RecipientId, x.IsRead });
        builder.HasIndex(x => new { x.RecipientId, x.CreatedAt });

        builder.ForeignKey<Notification, Employee>(x => x.RecipientId);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(50).IsRequired();
        builder.Property(x => x.OldValues).HasColumnType(SqlTypes.Jsonb);
        builder.Property(x => x.NewValues).HasColumnType(SqlTypes.Jsonb);

        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => new { x.EntityName, x.EntityId });
    }
}
