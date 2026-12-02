using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class SalaryStructureConfiguration : IEntityTypeConfiguration<SalaryStructure>
{
    public void Configure(EntityTypeBuilder<SalaryStructure> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
        builder.Property(x => x.BaseSalary).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.Allowances).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.Deductions).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.TaxRate).HasColumnType(SqlTypes.Rate);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.EmployeeId, x.EffectiveFrom });

        builder.ForeignKey<SalaryStructure, Employee>(x => x.EmployeeId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_salary_structures_dates", "effective_to IS NULL OR effective_to >= effective_from");
            t.HasCheckConstraint("ck_salary_structures_amounts", "base_salary >= 0 AND allowances >= 0 AND deductions >= 0");
            t.HasCheckConstraint("ck_salary_structures_tax_rate", "tax_rate >= 0 AND tax_rate <= 1");
        });
    }
}

public sealed class PayrollRunConfiguration : IEntityTypeConfiguration<PayrollRun>
{
    public void Configure(EntityTypeBuilder<PayrollRun> builder)
    {
        builder.ConfigureBase();
        builder.ConfigureVersion();
        builder.Property(x => x.TotalGross).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.TotalNet).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.PeriodStart, x.PeriodEnd })
            .IsUnique()
            .HasDatabaseName("ux_payroll_runs_period_active")
            .HasFilter("\"status\" <> 'Cancelled'");

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_payroll_runs_period", "period_end >= period_start");
            t.HasCheckConstraint("ck_payroll_runs_totals", "total_gross >= 0 AND total_net >= 0");
        });
    }
}

public sealed class PayslipConfiguration : IEntityTypeConfiguration<Payslip>
{
    public void Configure(EntityTypeBuilder<Payslip> builder)
    {
        builder.ConfigureBase();
        builder.ConfigureVersion();
        builder.Property(x => x.Gross).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.Deductions).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.Tax).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.Net).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.PayrollRunId, x.EmployeeId }).IsUnique();

        builder.ForeignKey<Payslip, PayrollRun>(x => x.PayrollRunId);
        builder.ForeignKey<Payslip, Employee>(x => x.EmployeeId);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_payslips_amounts", "gross >= 0 AND deductions >= 0 AND tax >= 0 AND net >= 0"));
    }
}

public sealed class PerformanceReviewConfiguration : IEntityTypeConfiguration<PerformanceReview>
{
    public void Configure(EntityTypeBuilder<PerformanceReview> builder)
    {
        builder.ConfigureBase();
        builder.ConfigureVersion();
        builder.Property(x => x.SelfAssessment).HasMaxLength(2000);
        builder.Property(x => x.ManagerFeedback).HasMaxLength(2000);
        builder.Property(x => x.Rating).HasColumnType("numeric(4,2)");
        builder.Property(x => x.Comments).HasMaxLength(4000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.EmployeeId, x.PeriodStart });
        builder.HasIndex(x => new { x.EmployeeId, x.CycleId })
            .IsUnique()
            .HasDatabaseName("ux_performance_reviews_employee_cycle")
            .HasFilter("\"cycle_id\" IS NOT NULL");

        builder.ForeignKey<PerformanceReview, ReviewCycle>(x => x.CycleId);
        builder.ForeignKey<PerformanceReview, Employee>(x => x.EmployeeId);
        builder.ForeignKey<PerformanceReview, Employee>(x => x.ReviewerId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_performance_reviews_period", "period_end >= period_start");
            t.HasCheckConstraint("ck_performance_reviews_rating", "rating IS NULL OR (rating >= 0 AND rating <= 10)");
        });
    }
}

public sealed class GoalConfiguration : IEntityTypeConfiguration<Goal>
{
    public void Configure(EntityTypeBuilder<Goal> builder)
    {
        builder.ConfigureBase();
        builder.ConfigureVersion();
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.ProgressPercent).HasColumnType(SqlTypes.Rate);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.EmployeeId, x.DueDate });

        builder.ForeignKey<Goal, Employee>(x => x.EmployeeId);
        builder.ForeignKey<Goal, PerformanceReview>(x => x.ReviewId);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_goals_progress", "progress_percent >= 0 AND progress_percent <= 100"));
    }
}
