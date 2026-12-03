using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class BenefitPlanConfiguration : IEntityTypeConfiguration<BenefitPlan>
{
    public void Configure(EntityTypeBuilder<BenefitPlan> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.EmployerCostPerMonth).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.EmployeeCostPerMonth).HasColumnType(SqlTypes.Money);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.PlanType);

        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_benefit_plans_employer_cost_nonnegative", "employer_cost_per_month >= 0");
            t.HasCheckConstraint("ck_benefit_plans_employee_cost_nonnegative", "employee_cost_per_month >= 0");
        });
    }
}

public sealed class DependentConfiguration : IEntityTypeConfiguration<Dependent>
{
    public void Configure(EntityTypeBuilder<Dependent> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Relationship).HasMaxLength(50).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.EmployeeId);

        builder.ForeignKey<Dependent, Employee>(x => x.EmployeeId);
    }
}

public sealed class BenefitEnrollmentConfiguration : IEntityTypeConfiguration<BenefitEnrollment>
{
    public void Configure(EntityTypeBuilder<BenefitEnrollment> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.EmployeeId, x.BenefitPlanId });
        builder.HasIndex(x => x.Status);

        builder.ForeignKey<BenefitEnrollment, Employee>(x => x.EmployeeId);
        builder.ForeignKey<BenefitEnrollment, BenefitPlan>(x => x.BenefitPlanId);
        builder.ForeignKey<BenefitEnrollment, Dependent>(x => x.DependentId);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_benefit_enrollments_dates", "effective_to IS NULL OR effective_to >= effective_from"));
    }
}
