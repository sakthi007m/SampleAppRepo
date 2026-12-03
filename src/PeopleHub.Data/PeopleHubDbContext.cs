using System.Reflection;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data.Configurations;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Providers;

namespace PeopleHub.Data;

public class PeopleHubDbContext : DbContext
{
    private readonly ICurrentTenantService _currentTenant;

    public PeopleHubDbContext(
        DbContextOptions<PeopleHubDbContext> options, ICurrentTenantService? currentTenant = null)
        : base(options)
    {
        _currentTenant = currentTenant ?? NullCurrentTenantService.Instance;
    }

    /// <summary>
    /// The tenant every HasQueryFilter lambda compares TenantId against. Read live on every query
    /// (not captured at model-build time), via the ambient ICurrentTenantService. Falls back to
    /// Guid.Empty when no tenant is resolved (no HTTP request, header or claim) rather than
    /// throwing, so design-time/tooling/tests that construct this context directly still work -
    /// they all share one consistent "no tenant" bucket instead of seeing every other tenant's data.
    /// </summary>
    private Guid EffectiveTenantId => _currentTenant.TenantId ?? Guid.Empty;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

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
    public DbSet<ShiftPattern> ShiftPatterns => Set<ShiftPattern>();
    public DbSet<EmployeeShiftAssignment> EmployeeShiftAssignments => Set<EmployeeShiftAssignment>();
    public DbSet<LeavePolicy> LeavePolicies => Set<LeavePolicy>();
    public DbSet<CustomFieldDefinition> CustomFieldDefinitions => Set<CustomFieldDefinition>();
    public DbSet<CustomFieldValue> CustomFieldValues => Set<CustomFieldValue>();
    public DbSet<WorkflowDefinition> WorkflowDefinitions => Set<WorkflowDefinition>();
    public DbSet<WorkflowStep> WorkflowSteps => Set<WorkflowStep>();
    public DbSet<WorkflowInstance> WorkflowInstances => Set<WorkflowInstance>();
    public DbSet<WorkflowStepInstance> WorkflowStepInstances => Set<WorkflowStepInstance>();
    public DbSet<ReportDefinition> ReportDefinitions => Set<ReportDefinition>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<OnboardingChecklist> OnboardingChecklists => Set<OnboardingChecklist>();
    public DbSet<OnboardingTask> OnboardingTasks => Set<OnboardingTask>();
    public DbSet<OffboardingChecklist> OffboardingChecklists => Set<OffboardingChecklist>();
    public DbSet<OffboardingTask> OffboardingTasks => Set<OffboardingTask>();
    public DbSet<PersonDocument> PersonDocuments => Set<PersonDocument>();
    public DbSet<BenefitPlan> BenefitPlans => Set<BenefitPlan>();
    public DbSet<Dependent> Dependents => Set<Dependent>();
    public DbSet<BenefitEnrollment> BenefitEnrollments => Set<BenefitEnrollment>();
    public DbSet<HelpdeskCase> HelpdeskCases => Set<HelpdeskCase>();
    public DbSet<HelpdeskCaseComment> HelpdeskCaseComments => Set<HelpdeskCaseComment>();
    public DbSet<Survey> Surveys => Set<Survey>();
    public DbSet<SurveyQuestion> SurveyQuestions => Set<SurveyQuestion>();
    public DbSet<SurveyResponse> SurveyResponses => Set<SurveyResponse>();
    public DbSet<SurveyAnswer> SurveyAnswers => Set<SurveyAnswer>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<WebhookDeliveryLog> WebhookDeliveryLogs => Set<WebhookDeliveryLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PeopleHubDbContext).Assembly);
        ApplyTenantQueryFilters(modelBuilder);
        ApplySqlServerMapping(modelBuilder);
    }

    private static readonly MethodInfo SetTenantFilterMethod = typeof(PeopleHubDbContext)
        .GetMethod(nameof(SetTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

    /// <summary>
    /// Every entity deriving from Entity (i.e. every tenant-scoped table) gets a global query
    /// filter restricting it to the current tenant - this is what makes tenant isolation
    /// unconditional instead of a per-service "don't forget the WHERE clause" discipline.
    /// Tenant and Permission (GlobalEntity) are deliberately excluded.
    /// </summary>
    private void ApplyTenantQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (typeof(Entity).IsAssignableFrom(entityType.ClrType))
            {
                SetTenantFilterMethod.MakeGenericMethod(entityType.ClrType).Invoke(this, new object[] { modelBuilder });
            }
        }
    }

    private void SetTenantFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : Entity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e => e.TenantId == EffectiveTenantId);
    }

    /// <summary>Adds the rowversion concurrency token to every IVersioned entity, plus bracketed filtered indexes.</summary>
    private void ApplySqlServerMapping(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (typeof(IVersioned).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property<byte[]>(VersionTokenExtensions.SqlServerRowVersionProperty)
                    .IsRowVersion()
                    .HasColumnName("row_version");
            }
        }

        modelBuilder.Entity<PayrollRun>()
            .HasIndex(x => new { x.TenantId, x.PeriodStart, x.PeriodEnd })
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

    /// <summary>Stamps CreatedAt/UpdatedAt with UTC (offset 0).</summary>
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
                // Stamp from the ambient tenant unless the caller already set one explicitly
                // (tenant bootstrap creates its first rows before any request is scoped to them).
                if (entry.Entity.TenantId == Guid.Empty)
                {
                    entry.Entity.TenantId = EffectiveTenantId;
                }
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
