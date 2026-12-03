using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.DefaultDaysPerYear).HasColumnType(SqlTypes.Days);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_leave_types_default_days_nonnegative", "default_days_per_year >= 0"));
    }
}

public sealed class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Balance).HasColumnType(SqlTypes.Days);
        builder.Property(x => x.Used).HasColumnType(SqlTypes.Days);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.EmployeeId, x.LeaveTypeId, x.Year }).IsUnique();

        builder.ForeignKey<LeaveBalance, Employee>(x => x.EmployeeId);
        builder.ForeignKey<LeaveBalance, LeaveType>(x => x.LeaveTypeId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_leave_balances_balance_nonnegative", "balance >= 0");
            t.HasCheckConstraint("ck_leave_balances_used_nonnegative", "used >= 0");
        });
    }
}

public sealed class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Days).HasColumnType(SqlTypes.Days);
        builder.Property(x => x.Reason).HasMaxLength(1000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.EmployeeId, x.StartDate });

        builder.ForeignKey<LeaveRequest, Employee>(x => x.EmployeeId);
        builder.ForeignKey<LeaveRequest, LeaveType>(x => x.LeaveTypeId);
        builder.ForeignKey<LeaveRequest, Employee>(x => x.ReviewedById);
        builder.ForeignKey<LeaveRequest, Employee>(x => x.CancelledById);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_leave_requests_dates", "end_date >= start_date");
            t.HasCheckConstraint("ck_leave_requests_days_positive", "days > 0");
        });
    }
}

public sealed class LeavePolicyConfiguration : IEntityTypeConfiguration<LeavePolicy>
{
    public void Configure(EntityTypeBuilder<LeavePolicy> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.AccrualDaysPerYear).HasColumnType(SqlTypes.Days);
        builder.Property(x => x.MaxCarryForwardDays).HasColumnType(SqlTypes.Days);
        builder.Property(x => x.MaxBalanceDays).HasColumnType(SqlTypes.Days);
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.LeaveTypeId, x.DesignationId });

        builder.ForeignKey<LeavePolicy, LeaveType>(x => x.LeaveTypeId);
        builder.ForeignKey<LeavePolicy, Designation>(x => x.DesignationId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_leave_policies_accrual_nonnegative", "accrual_days_per_year >= 0");
            t.HasCheckConstraint("ck_leave_policies_carry_forward_nonnegative", "max_carry_forward_days >= 0");
            t.HasCheckConstraint("ck_leave_policies_max_balance_nonnegative", "max_balance_days >= 0");
        });
    }
}
