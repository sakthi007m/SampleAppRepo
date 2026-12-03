using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeopleHub.Data.Entities;

namespace PeopleHub.Data.Configurations;

public sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}

public sealed class DesignationConfiguration : IEntityTypeConfiguration<Designation>
{
    public void Configure(EntityTypeBuilder<Designation> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Title).HasMaxLength(150).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.Title }).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("ck_designations_level_nonnegative", "level >= 0"));
    }
}

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(320).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(30);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        builder.HasIndex(x => x.Status);

        builder.ForeignKey<Employee, Department>(x => x.DepartmentId);
        builder.ForeignKey<Employee, Designation>(x => x.DesignationId);
        builder.ForeignKey<Employee, Employee>(x => x.ManagerId);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_employees_termination_after_hire",
            "termination_date IS NULL OR termination_date >= hire_date"));
    }
}

public sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ConfigureBase();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.StringEnum(x => x.Status);

        builder.HasIndex(x => new { x.EmployeeId, x.Date }).IsUnique();
        builder.HasIndex(x => x.Status);

        builder.ForeignKey<AttendanceRecord, Employee>(x => x.EmployeeId);

        builder.ToTable(t => t.HasCheckConstraint(
            "ck_attendance_checkout_after_checkin",
            "check_out IS NULL OR check_in IS NULL OR check_out >= check_in"));
    }
}
