using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Configurations;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data;

public class PeopleHubDbContext : DbContext
{
    public PeopleHubDbContext(DbContextOptions<PeopleHubDbContext> options)
        : base(options)
    {
    }

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Designation> Designations => Set<Designation>();
    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectAssignment> ProjectAssignments => Set<ProjectAssignment>();
    public DbSet<ProjectTask> Tasks => Set<ProjectTask>();
    public DbSet<Timesheet> Timesheets => Set<Timesheet>();
    public DbSet<TimesheetEntry> TimesheetEntries => Set<TimesheetEntry>();
    public DbSet<SalaryStructure> SalaryStructures => Set<SalaryStructure>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<Payslip> Payslips => Set<Payslip>();
    public DbSet<PerformanceReview> PerformanceReviews => Set<PerformanceReview>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<JobOpening> JobOpenings => Set<JobOpening>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<Interview> Interviews => Set<Interview>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<AssetAssignment> AssetAssignments => Set<AssetAssignment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ProjectTaskComment> TaskComments => Set<ProjectTaskComment>();
    public DbSet<ProjectTaskActivity> TaskActivities => Set<ProjectTaskActivity>();
    public DbSet<ExpenseApprovalEvent> ExpenseApprovalEvents => Set<ExpenseApprovalEvent>();
    public DbSet<ExpenseIdempotencyKey> ExpenseIdempotencyKeys => Set<ExpenseIdempotencyKey>();
    public DbSet<ReviewCycle> ReviewCycles => Set<ReviewCycle>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<AttendanceCorrectionRequest> AttendanceCorrections => Set<AttendanceCorrectionRequest>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<OnboardingChecklist> OnboardingChecklists => Set<OnboardingChecklist>();
    public DbSet<OnboardingTask> OnboardingTasks => Set<OnboardingTask>();
    public DbSet<PersonDocument> PersonDocuments => Set<PersonDocument>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PeopleHubDbContext).Assembly);
        ApplyProviderMapping(modelBuilder);
    }

    /// <summary>
    /// Provider pass. Postgres is left exactly as configured (xmin, jsonb, quoted filters) so its snapshot
    /// is unchanged; SQL Server gets rowversion, nvarchar(max) and bracketed filters.
    /// </summary>
    private void ApplyProviderMapping(ModelBuilder modelBuilder)
    {
        if (!Database.IsSqlServer())
        {
            return;
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (typeof(IVersioned).IsAssignableFrom(entityType.ClrType))
            {
                var entity = modelBuilder.Entity(entityType.ClrType);
                entity.Ignore(nameof(IVersioned.Version));
                entity.Property<byte[]>(VersionTokenExtensions.SqlServerRowVersionProperty)
                    .IsRowVersion()
                    .HasColumnName("row_version");
            }

            foreach (var property in entityType.GetProperties())
            {
                if ((property.FindAnnotation("Relational:ColumnType")?.Value as string) == SqlTypes.Jsonb)
                {
                    modelBuilder.Entity(entityType.ClrType).Property(property.Name).HasColumnType("nvarchar(max)");
                }
            }
        }

        modelBuilder.Entity<PayrollRun>()
            .HasIndex(x => new { x.PeriodStart, x.PeriodEnd })
            .HasDatabaseName("ux_payroll_runs_period_active")
            .HasFilter("[status] <> 'Cancelled'");
        modelBuilder.Entity<TimesheetEntry>()
            .HasIndex(x => new { x.TimesheetId, x.ProjectId, x.WorkDate })
            .HasDatabaseName("ux_timesheet_entries_no_task")
            .HasFilter("[task_id] IS NULL");
        modelBuilder.Entity<TimesheetEntry>()
            .HasIndex(x => new { x.TimesheetId, x.ProjectId, x.TaskId, x.WorkDate })
            .HasDatabaseName("ux_timesheet_entries_task")
            .HasFilter("[task_id] IS NOT NULL");
        modelBuilder.Entity<AssetAssignment>()
            .HasIndex(x => x.AssetId)
            .HasDatabaseName("ux_asset_assignments_asset_open")
            .HasFilter("[returned_at] IS NULL");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Stamps CreatedAt/UpdatedAt with UTC (offset 0, as Npgsql timestamptz requires).</summary>
    private void ApplyAuditTimestamps()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (var entry in ChangeTracker.Entries<Employee>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                // SQL Server compares case-insensitively and PostgreSQL does not; one stored casing gives both the same uniqueness.
                entry.Entity.Email = entry.Entity.Email.Trim().ToLowerInvariant();
                entry.Entity.Code = entry.Entity.Code.Trim().ToUpperInvariant();
            }
        }

        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                if (entry.Entity is AuditableEntity addedEntity)
                {
                    addedEntity.UpdatedAt = now;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(x => x.CreatedAt).IsModified = false;
                if (entry.Entity is AuditableEntity modifiedEntity)
                {
                    modifiedEntity.UpdatedAt = now;
                }
            }
        }
    }
}
