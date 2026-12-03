# Database

## Service API for endpoints

All in `PeopleHub.Data.Services`, registered by `AddPeopleHubServices()`. Existing signatures are unchanged;
members below marked NEW are additions. Not-found throws `EntityNotFoundException`, bad state
`InvalidStateTransitionException`, bad input `ArgumentException`/`InvalidLeaveRequestException`/`InvalidAssetException`.

```csharp
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);   // NEW

public interface ILeaveService {
  // existing: ApproveAsync(Guid leaveRequestId, Guid approverId, ct), CancelAsync(Guid id, ct), CancelAsync(Guid id, Guid cancelledById, ct)
  // NEW. Days = Mon-Fri working days in [start,end]; throws InvalidLeaveRequestException (end<start, no working days,
  // reason>1000), EntityNotFoundException (leave type), EmployeeNotActiveException, InsufficientLeaveBalanceException
  // (any year of the span lacks balance).
  Task<LeaveRequest> RequestAsync(Guid employeeId, Guid leaveTypeId, DateOnly startDate, DateOnly endDate, string? reason, CancellationToken ct = default);
  // NEW. Rejects a Pending request.
  Task<LeaveRequest> RejectAsync(Guid leaveRequestId, Guid approverId, CancellationToken ct = default);
  // NEW. Newest first (StartDate desc). page is 1-based, pageSize 1..200.
  Task<PagedResult<LeaveRequest>> ListRequestsAsync(Guid? employeeId, LeaveRequestStatus? status, int page = 1, int pageSize = 50, CancellationToken ct = default);
  Task<LeaveRequest> GetRequestAsync(Guid leaveRequestId, CancellationToken ct = default);               // NEW
  Task<IReadOnlyList<LeaveBalance>> GetBalancesAsync(Guid employeeId, int? year = null, CancellationToken ct = default); // NEW
  Task<IReadOnlyList<LeaveType>> ListLeaveTypesAsync(CancellationToken ct = default);                    // NEW
}

public interface IPayrollService {
  // existing: RunPayrollAsync(int year, int month, ct)
  Task<PagedResult<PayrollRun>> ListRunsAsync(int page = 1, int pageSize = 50, CancellationToken ct = default);       // NEW, period desc
  Task<PayrollRun> GetRunAsync(Guid payrollRunId, CancellationToken ct = default);                                    // NEW
  Task<PagedResult<Payslip>> ListPayslipsAsync(Guid? payrollRunId, Guid? employeeId, int page = 1, int pageSize = 50, CancellationToken ct = default); // NEW
}

public interface IAssetService {
  // existing: AssignAsync(Guid assetId, Guid employeeId, string? notes = null, ct), ReturnAsync(Guid assetId, ct)
  Task<Asset> CreateAsync(string tag, string name, string? category, string? serialNumber, DateOnly? purchaseDate, decimal purchaseCost, CancellationToken ct = default); // NEW; tag unique -> DuplicateAssetTagException
  Task<Asset> UpdateAsync(Guid assetId, string name, string? category, string? serialNumber, DateOnly? purchaseDate, decimal purchaseCost, CancellationToken ct = default); // NEW; tag immutable; not allowed when Retired
  Task<Asset> RetireAsync(Guid assetId, CancellationToken ct = default);   // NEW; Available or InRepair only, else InvalidStateTransitionException
  Task<Asset> GetAsync(Guid assetId, CancellationToken ct = default);      // NEW
  Task<PagedResult<Asset>> ListAsync(AssetStatus? status, string? search, int page = 1, int pageSize = 50, CancellationToken ct = default); // NEW; search = name/tag contains
  Task<PagedResult<AssetAssignment>> ListAssignmentsAsync(Guid? assetId, Guid? employeeId, bool activeOnly, int page = 1, int pageSize = 50, CancellationToken ct = default); // NEW
}
```

Other changes: `Timesheet.FirstSubmittedAt` (DateTimeOffset?, set on first submit, never changed); add-entry and submit
now throw `EmployeeNotActiveException` for inactive owners. Employee `Email` is stored lower-case and `Code`
upper-case (normalized in `SaveChanges`); look-ups by email/code should normalize the same way.

Source of truth: `src/PeopleHub.Data/Entities/` and `src/PeopleHub.Data/Configurations/`.
SQL Server is the only supported provider; its migrations are in
`src/PeopleHub.Data.Migrations.SqlServer/Migrations/`. `InitialCreate` creates 26 tables;
`ModulesSchemaExtension` adds 12 more.

Column names below are the snake_case names in the database.

## Upgrading databases that already have data

- **`TimesheetReviewAndPositiveHours` (TS-1).** That migration replaces `hours >= 0 AND hours <= 24` with
  `hours > 0 AND hours <= 24`. It cannot be edited, and it fails if any entry has `hours = 0` (the old rule
  allowed 0). Run this pre-check on the target database before `dotnet ef database update`; delete or fix every
  row it returns (the service already refuses 0 hours, so these rows are legacy):
  `SELECT id, timesheet_id, work_date FROM timesheet_entries WHERE hours <= 0;`
  A database that already passed that migration needs nothing.
- **`TimesheetUniquenessAndCaseParity`** (new, safe on existing data). It adds `timesheets.first_submitted_at`
  (back-filled from `submitted_at`) and two filtered unique indexes on `timesheet_entries`:
  `ux_timesheet_entries_no_task` on `(timesheet_id, project_id, work_date) WHERE task_id IS NULL` and
  `ux_timesheet_entries_task` on `(timesheet_id, project_id, task_id, work_date) WHERE task_id IS NOT NULL`.
  Before creating them it merges duplicate entries into the oldest one (hours summed, capped at 24) and copies
  the removed rows to `timesheet_entries_dedupe_archive`, a plain table outside the EF model that can be
  dropped once reviewed. It also lower-cases `employees.email` and upper-cases `employees.code`, skipping any
  row whose normalized value would collide with another row.
- **`ModulesSchemaExtension`** (safe on existing data). Adds the module tables and columns below. Every new
  NOT NULL column has a default (`tasks.priority` = `Medium`, `tasks.progress_percent` = 0,
  `interviews.duration_minutes` = 60); new nullable columns are NULL on existing rows. The enum additions need no
  data change because enums are stored as strings: `WorkItemStatus` gains `InReview` and `Cancelled`,
  `ApplicationStatus` gains `Withdrawn`; existing stored values stay valid. New enums stored the same way:
  `TaskPriority` (`Low`, `Medium`, `High`, `Critical`), `AttendanceCorrectionStatus` (`Pending`, `Approved`,
  `Rejected`), `OfferStatus` (`Draft`, `Extended`, `Accepted`, `Declined`, `Expired`, `Withdrawn`),
  `OnboardingTaskStatus` (`Pending`, `Completed`, `Skipped`). It adds a `row_version` column to
  `tasks`, `performance_reviews`, `goals` and `review_cycles`. It drops
  `ix_tasks_assignee_id` and `ix_tasks_project_id`, replaced by composite indexes.
- Employee `email` (lower-case) and `code` (upper-case) are normalized on every save, so uniqueness is
  case-insensitive.

## Rules that apply to every table

- **Primary key:** `id`, type `uuid`, generated in application code.
- **Timestamps:** `created_at` on every table. `updated_at` on every table except
  `audit_logs`. Both are `timestamp with time zone`, set in UTC by `SaveChanges`.
- **Dates with no time of day** (hire date, period start, due date) are `date`.
- **Enums** are `varchar(30)` strings, not numbers. No database check restricts
  the allowed values; the C# enum does.
- **Foreign keys** all use `ON DELETE RESTRICT`. Deleting a parent that still has
  children fails with SQLSTATE `23503`.
- EF Core also adds a plain index on each foreign key column by convention. Those
  are not listed below.
- **`tenant_id`** on every table except `tenants` and `permissions` (see "Multi-tenancy"
  below) — a required FK to `tenants`, with a plain index, added centrally by
  `ConfigurationExtensions.ConfigureBase` so no per-entity configuration repeats it.

## Multi-tenancy

Every business table carries `tenant_id`, enforced at the EF Core model level by a global
query filter (`PeopleHubDbContext.ApplyTenantQueryFilters`) applied to every entity deriving
from the `Entity` base class — not a per-service `WHERE` clause. The filter compares against
the ambient tenant (JWT `tenant_id` claim once authenticated, or the `X-Tenant-Id` header
before authentication); when none is resolved (no request, local tooling, most existing
tests), it falls back to a fixed `Guid.Empty` "no tenant" bucket rather than disabling the
filter — fails closed, not open. New rows are stamped with the ambient tenant automatically
on insert unless the caller already set `TenantId` (tenant bootstrap does, since it runs
before any tenant context exists).

A unique index that was global before multi-tenancy (department name, designation title,
employee code/email, leave type name, review cycle name, holiday date, project code, asset
tag, candidate email, the payroll-run active-period index) now leads with `tenant_id`, so two
tenants can use the same value. Unique indexes built from another tenant-scoped table's GUID
FK (e.g. `(employee_id, leave_type_id, year)`) did not need this — a GUID is already globally
unique, so no column-level collision was possible across tenants.

## Tables

`UQ` = unique index. `IX` = plain index. `CK` = check constraint.
"FK" lists the column and the table it points to.

### Organization and people

**departments**: `name` varchar(150), `description` varchar(1000) null.
- UQ (`tenant_id`, `name`)

**designations**: `title` varchar(150), `level` int.
- UQ (`tenant_id`, `title`)
- CK `ck_designations_level_nonnegative`: `level >= 0`

**employees**: `code` varchar(30), `first_name` / `last_name` varchar(100), `email` varchar(320),
`phone` varchar(30) null, `date_of_birth` null, `hire_date`, `termination_date` null, `status` (versioned).
- FK `department_id` → departments, `designation_id` → designations, `manager_id` → employees (null, self-reference)
- UQ (`tenant_id`, `email`), UQ (`tenant_id`, `code`); IX `status`
- CK `ck_employees_termination_after_hire`: `termination_date IS NULL OR termination_date >= hire_date`

**attendance**: `employee_id`, `date`, `check_in` null, `check_out` null (both timestamptz), `status`.
- FK `employee_id` → employees
- UQ (`employee_id`, `date`): one row per employee per day. IX `status`
- CK `ck_attendance_checkout_after_checkin`: `check_out IS NULL OR check_in IS NULL OR check_out >= check_in`

### Leave

**leave_types**: `name` varchar(100), `default_days_per_year` numeric(6,2), `is_paid` bool.
- UQ (`tenant_id`, `name`)
- CK `ck_leave_types_default_days_nonnegative`: `default_days_per_year >= 0`

**leave_balances** (versioned): `employee_id`, `leave_type_id`, `year` int, `balance` numeric(6,2), `used` numeric(6,2).
- FK `employee_id` → employees, `leave_type_id` → leave_types
- UQ (`employee_id`, `leave_type_id`, `year`)
- CK `ck_leave_balances_balance_nonnegative`: `balance >= 0`; CK `ck_leave_balances_used_nonnegative`: `used >= 0`

**leave_requests**: `employee_id`, `leave_type_id`, `start_date`, `end_date`, `days` numeric(6,2),
`reason` varchar(1000) null, `status`, `reviewed_by_id` null, `reviewed_at` null,
`cancelled_by_id` null, `cancelled_at` null (set by `LeaveService.CancelAsync`; versioned).
- FK `employee_id` → employees, `leave_type_id` → leave_types, `reviewed_by_id` → employees, `cancelled_by_id` → employees
- IX `status`; IX (`employee_id`, `start_date`)
- CK `ck_leave_requests_dates`: `end_date >= start_date`; CK `ck_leave_requests_days_positive`: `days > 0`

### Projects and time

**projects**: `code` varchar(30), `name` varchar(200), `description` varchar(2000) null, `start_date`,
`end_date` null, `budget` numeric(18,2), `status`, `manager_id`.
- FK `manager_id` → employees (required)
- UQ (`tenant_id`, `code`); IX `status`
- CK `ck_projects_dates`: `end_date IS NULL OR end_date >= start_date`; CK `ck_projects_budget_nonnegative`: `budget >= 0`

**project_assignments**: `project_id`, `employee_id`, `role` varchar(100) null,
`allocation_percent` numeric(9,4), `start_date`, `end_date` null.
- FK `project_id` → projects, `employee_id` → employees
- UQ (`project_id`, `employee_id`)
- CK `ck_project_assignments_dates`: `end_date IS NULL OR end_date >= start_date`
- CK `ck_project_assignments_allocation`: `allocation_percent >= 0 AND allocation_percent <= 100`

**tasks** (entity `ProjectTask`): `project_id`, `title` varchar(250), `description` varchar(4000) null,
`assignee_id` null, `status`, `due_date` null, `estimated_hours` numeric(6,2).
- FK `project_id` → projects, `assignee_id` → employees
- IX `status`; IX (`project_id`, `status`); IX (`assignee_id`, `status`); IX `due_date`
- CK `ck_tasks_estimated_hours_nonnegative`: `estimated_hours >= 0`
- CK `ck_tasks_progress`: `progress_percent >= 0 AND progress_percent <= 100`
- Added by `ModulesSchemaExtension`: `priority` (string enum, default `Medium`), `progress_percent` int (default 0),
  versioned. Statuses: `Todo`, `InProgress`, `Done`, `Blocked`, `InReview`, `Cancelled`.

**task_comments**: `task_id`, `author_id`, `body` varchar(4000).
- FK `task_id` → tasks, `author_id` → employees; IX `task_id`

**task_activities** (append-only, no `updated_at`): `task_id`, `actor_id` null, `action` varchar(50),
`old_value` varchar(500) null, `new_value` varchar(500) null.
- FK `task_id` → tasks, `actor_id` → employees; IX (`task_id`, `created_at`)

**timesheets** (versioned): `employee_id`, `week_start_date`, `status`, `submitted_at` null, `approved_by_id` null, `rejected_by_id` null, `rejection_reason` varchar(1000) null.
- FK `employee_id` → employees, `approved_by_id` → employees, `rejected_by_id` → employees
- UQ (`employee_id`, `week_start_date`); IX `status`
- No check constraints. `TimesheetService` enforces the Monday week start, Draft/Rejected-only edits and the review workflow.

**timesheet_entries**: `timesheet_id`, `project_id`, `task_id` null, `work_date`, `hours` numeric(6,2), `notes` varchar(1000) null.
- FK `timesheet_id` → timesheets, `project_id` → projects, `task_id` → tasks
- IX (`timesheet_id`, `work_date`). Not unique, so two entries for the same day and task are allowed.
- CK `ck_timesheet_entries_hours`: `hours > 0 AND hours <= 24`
- `TimesheetService` additionally limits a day's total to 24 hours and requires a project assignment covering the work date.

### Payroll

**salary_structures**: `employee_id`, `effective_from`, `effective_to` null, `currency` char(3),
`base_salary`, `allowances`, `deductions` (all numeric(18,2)), `tax_rate` numeric(9,4).
- FK `employee_id` → employees
- IX (`employee_id`, `effective_from`). Not unique, so overlapping periods are not blocked by the database.
- CK `ck_salary_structures_dates`: `effective_to IS NULL OR effective_to >= effective_from`
- CK `ck_salary_structures_amounts`: `base_salary >= 0 AND allowances >= 0 AND deductions >= 0`
- CK `ck_salary_structures_tax_rate`: `tax_rate >= 0 AND tax_rate <= 1` (a fraction: 0.2 is 20%)

**payroll_runs** (versioned): `period_start`, `period_end`, `status`, `total_gross`, `total_net` (numeric(18,2)), `processed_at` null.
- IX `status`
- **Filtered unique index** `ux_payroll_runs_period_active` on (`tenant_id`, `period_start`, `period_end`)
  `WHERE [status] <> 'Cancelled'`. Only one non-cancelled run per period per tenant. A cancelled run
  does not block a new one.
- CK `ck_payroll_runs_period`: `period_end >= period_start`; CK `ck_payroll_runs_totals`: `total_gross >= 0 AND total_net >= 0`

**payslips** (versioned): `payroll_run_id`, `employee_id`, `gross`, `deductions`, `tax`, `net` (all numeric(18,2)), `status`.
- FK `payroll_run_id` → payroll_runs, `employee_id` → employees
- UQ (`payroll_run_id`, `employee_id`); IX `status`
- CK `ck_payslips_amounts`: all four amounts `>= 0`

Neither `payroll_runs` nor `payslips` has a currency column. Currency lives on `salary_structures` only.

### Performance

**performance_reviews**: `employee_id`, `reviewer_id`, `period_start`, `period_end`,
`rating` numeric(4,2) null, `comments` varchar(4000) null, `status`.
- FK `employee_id` → employees, `reviewer_id` → employees
- IX `status`; IX (`employee_id`, `period_start`)
- CK `ck_performance_reviews_period`: `period_end >= period_start`
- CK `ck_performance_reviews_rating`: `rating IS NULL OR (rating >= 0 AND rating <= 10)`

Added by `ModulesSchemaExtension` to **performance_reviews** (now versioned): `cycle_id` null,
`self_assessment` varchar(2000) null, `self_assessed_at` null, `manager_feedback` varchar(2000) null,
`finalized_at` null, `acknowledged_at` null.
- FK `cycle_id` → review_cycles; partial UQ `ux_performance_reviews_employee_cycle` on (`employee_id`, `cycle_id`)
  `WHERE [cycle_id] IS NOT NULL`

**review_cycles** (versioned): `name` varchar(100), `period_start`, `period_end`, `self_assessment_due_on`,
`manager_review_due_on`.
- UQ (`tenant_id`, `name`)
- CK `ck_review_cycles_dates`: `period_end >= period_start`, `self_assessment_due_on >= period_start` and
  `manager_review_due_on >= self_assessment_due_on`

**goals** (now versioned): `employee_id`, `review_id` null, `title` varchar(250), `description` varchar(4000) null,
`due_date` null, `progress_percent` numeric(9,4), `status`.
- FK `employee_id` → employees, `review_id` → performance_reviews
- IX `status`; IX (`employee_id`, `due_date`)
- CK `ck_goals_progress`: `progress_percent >= 0 AND progress_percent <= 100`

### Recruitment

**job_openings**: `title` varchar(200), `description` varchar(8000) null, `department_id`,
`designation_id` null, `positions` int, `opened_on`, `closed_on` null, `status`.
- FK `department_id` → departments, `designation_id` → designations
- IX `status`
- CK `ck_job_openings_dates`: `closed_on IS NULL OR closed_on >= opened_on`; CK `ck_job_openings_positions`: `positions > 0`

**candidates**: `first_name` / `last_name` varchar(100), `email` varchar(320), `phone` varchar(30) null, `resume_url` varchar(2000) null.
- UQ (`tenant_id`, `email`)

**job_applications**: `job_opening_id`, `candidate_id`, `applied_at`, `status`, `employee_id` null (set when hired and converted).
- FK `job_opening_id` → job_openings, `candidate_id` → candidates, `employee_id` → employees; IX `employee_id`
- `status` values: `Applied`, `Screening`, `Interviewing`, `Offered`, `Hired`, `Rejected`, `Withdrawn`
- UQ (`job_opening_id`, `candidate_id`); IX `status`

**interviews**: `job_application_id`, `interviewer_id`, `scheduled_at`, `status`, `duration_minutes` int (default 60), `score` int null, `feedback` varchar(4000) null.
- CK `ck_interviews_duration`: `duration_minutes > 0`
- FK `job_application_id` → job_applications, `interviewer_id` → employees
- IX `status`; IX (`interviewer_id`, `scheduled_at`)
- CK `ck_interviews_score`: `score IS NULL OR (score >= 0 AND score <= 10)`

**offers**: `job_application_id`, `salary` numeric(18,2), `currency` char(3), `start_date`, `expires_on`, `status`.
- FK `job_application_id` → job_applications; IX (`job_application_id`, `status`)
- CK `ck_offers_salary_nonnegative`: `salary >= 0`

**onboarding_checklists**: `employee_id`, `job_application_id` null, `title` varchar(200).
- FK `employee_id` → employees, `job_application_id` → job_applications; IX `employee_id`

**onboarding_tasks**: `checklist_id`, `title` varchar(250), `description` varchar(2000) null, `assignee_id` null,
`due_date` null, `status`, `completed_at` null.
- FK `checklist_id` → onboarding_checklists, `assignee_id` → employees; IX (`checklist_id`, `status`); IX `assignee_id`

**person_documents**: `candidate_id` null, `employee_id` null, `document_type` varchar(50), `file_name` varchar(260),
`storage_reference` varchar(500), `content_type` varchar(100) null, `size_bytes` bigint null, `uploaded_by_id` null.
- FK `candidate_id` → candidates, `employee_id` → employees, `uploaded_by_id` → employees
- CK `ck_person_documents_owner`: exactly one of `candidate_id` and `employee_id` is set; CK `ck_person_documents_size`: `size_bytes IS NULL OR size_bytes >= 0`

### Expenses and assets

**expenses** (versioned): `employee_id`, `category` varchar(100), `description` varchar(1000) null,
`amount` numeric(18,2), `currency` char(3), `expense_date`, `status`, `approved_by_id` null, `rejected_by_id` null, `rejection_reason` varchar(1000) null.
- FK `employee_id` → employees, `approved_by_id` → employees, `rejected_by_id` → employees
- IX `status`; IX (`employee_id`, `expense_date`)
- CK `ck_expenses_amount_nonnegative`: `amount >= 0`
- Added by `ModulesSchemaExtension`: `receipt_reference` varchar(500) null, `rejection_reason` varchar(500) null,
  `reimbursed_at` null, `reimbursed_by_id` null (FK → employees).

**expense_approval_events** (append-only, no `updated_at`): `expense_id`, `actor_id`, `action` varchar(30)
(`Submitted`, `Approved`, `Rejected`, `Reimbursed`), `reason` varchar(500) null.
- FK `expense_id` → expenses, `actor_id` → employees; IX (`expense_id`, `created_at`)

**expense_idempotency_keys** (no `updated_at`): `expense_id`, `key` varchar(100), `operation` varchar(50).
- FK `expense_id` → expenses; UQ (`expense_id`, `key`, `operation`)

**assets**: `tag` varchar(50), `name` varchar(200), `category` varchar(100) null, `serial_number` varchar(100) null,
`purchase_date` null, `purchase_cost` numeric(18,2), `status` (versioned).
- UQ (`tenant_id`, `tag`); IX `status`
- CK `ck_assets_cost_nonnegative`: `purchase_cost >= 0`

**asset_assignments**: `asset_id`, `employee_id`, `assigned_at`, `returned_at` null, `notes` varchar(1000) null.
- FK `asset_id` → assets, `employee_id` → employees
- IX (`employee_id`, `assigned_at`); IX `asset_id`
- **Filtered unique index** `ux_asset_assignments_asset_open` on `asset_id` `WHERE [returned_at] IS NULL`.
  An asset can have at most one open (not returned) assignment.
- CK `ck_asset_assignments_dates`: `returned_at IS NULL OR returned_at >= assigned_at`

### Attendance and calendar

**attendance_corrections** (entity `AttendanceCorrectionRequest`): `employee_id` (the requester), `attendance_record_id` null,
`date`, `requested_check_in` null, `requested_check_out` null, `reason` varchar(1000), `status`
(`Pending`, `Approved`, `Rejected`), `reviewer_id` null, `review_note` varchar(1000) null, `reviewed_at` null.
- FK `employee_id` → employees, `reviewer_id` → employees, `attendance_record_id` → attendance
- IX `status`; IX (`employee_id`, `date`)
- CK `ck_attendance_corrections_times`: a requested check-in or check-out is present

**holidays**: `date`, `name` varchar(200), `location` varchar(100) null (null = everyone).
- UQ (`tenant_id`, `date`)

### System

**notifications**: `recipient_id`, `type` varchar(100), `title` varchar(250), `message` varchar(2000) null,
`is_read` bool, `read_at` null, `payload` nvarchar(max) null (JSON document).
- FK `recipient_id` → employees
- IX (`recipient_id`, `is_read`); IX (`recipient_id`, `created_at`)

**notification_preferences**: `employee_id`, `type` varchar(100) (type prefix such as `expense.`; `*` = default),
`in_app_enabled` bool, `email_enabled` bool, `push_enabled` bool.
- FK `employee_id` → employees; UQ (`employee_id`, `type`)

**audit_logs**: `actor_id` uuid null, `entity_name` varchar(100), `entity_id` varchar(100), `action` varchar(50),
`old_values` nvarchar(max) null, `new_values` nvarchar(max) null (JSON documents). No `updated_at`.
- IX `created_at`; IX (`entity_name`, `entity_id`)
- `actor_id` is **not** a foreign key, on purpose: log rows must survive any change to employee data.
- Written on every `SaveChanges` by `AuditSaveChangesInterceptor` (one row per insert/update/delete); read back via `GET /api/audit-logs`.

### Identity and tenancy (`Modules/Identity`)

**tenants** (not tenant-scoped — the root every other table's `tenant_id` points at): `name` varchar(200),
`slug` varchar(100), `is_active` bool.
- UQ `slug`

**permissions** (not tenant-scoped — one global catalog shared by every tenant): `code` varchar(100),
`description` varchar(500) null.
- UQ `code`

**roles**: `name` varchar(100). Every tenant gets its own four rows (`Admin`, `HR`, `Manager`,
`Employee`), seeded when the tenant is created.
- UQ (`tenant_id`, `name`)

**role_permissions**: `role_id`, `permission_id`.
- FK `role_id` → roles, `permission_id` → permissions
- UQ (`role_id`, `permission_id`)

**user_accounts**: `email` varchar(320), `password_hash` varchar(200), `role_id`, `employee_id` null
(optional self-service link), `is_active` bool.
- FK `role_id` → roles, `employee_id` → employees
- UQ (`tenant_id`, `email`)
- Replaces the old config-only `Auth:DevUsers` store. `password_hash` is written by
  `Microsoft.AspNetCore.Identity.PasswordHasher<UserAccount>`, never a plaintext password.

Policies (`PeopleHubPolicies`) still check the JWT role claim, not `role_permissions` — the
permission catalog is seeded and ready, but wiring the policies to it is future work, not done
in this pass.

### Configurability (not yet wired into existing flows)

These tables back new, additive capabilities. None of them change the behavior of the existing
Leave/Expense/Attendance services — a tenant can define a workflow, custom field or leave policy
today, but nothing reads it automatically yet (see `docs/roadmap-and-risks.md`).

**leave_policies**: `leave_type_id`, `designation_id` null (null = the leave type's default
policy), `accrual_days_per_year`, `max_carry_forward_days`, `max_balance_days` (all numeric(6,2)).
- FK `leave_type_id` → leave_types, `designation_id` → designations
- IX (`leave_type_id`, `designation_id`), not unique — `LeavePolicyService` checks for a duplicate
  pair itself (409) rather than relying on a nullable-column unique index.
- CK: all three amounts `>= 0`

**shift_patterns**: `name` varchar(100), `start_time`, `end_time` (both `time`), `grace_minutes` int.
- UQ (`tenant_id`, `name`)
- CK `ck_shift_patterns_grace_nonnegative`: `grace_minutes >= 0`

**employee_shift_assignments**: `employee_id`, `shift_pattern_id`, `effective_from`,
`effective_to` null (open-ended).
- FK `employee_id` → employees, `shift_pattern_id` → shift_patterns
- IX (`employee_id`, `effective_from`)
- CK `ck_employee_shift_assignments_dates`: `effective_to IS NULL OR effective_to >= effective_from`

**custom_field_definitions**: `entity_type` (`Employee`/`Project`/`Asset`), `name` varchar(100),
`data_type` (`Text`/`Number`/`Date`/`Boolean`), `is_required` bool.
- UQ (`tenant_id`, `entity_type`, `name`)

**custom_field_values**: `field_id`, `entity_id` (the Employee/Project/Asset row), `value`
varchar(2000) null, stored as text and parsed per the field's `data_type`.
- FK `field_id` → custom_field_definitions
- UQ (`field_id`, `entity_id`)
- `entity_id` is **not** a foreign key, on purpose: one generic value table serves three different
  parent tables depending on the field's `entity_type`.

**workflow_definitions**: `module_type` (`Leave`/`Expense`/`Payroll`/`Recruitment`), `name`
varchar(100), `is_active` bool. At most one active definition per (tenant, module_type) —
`IWorkflowEngine.DefineAsync` deactivates the previous one.
- IX (`tenant_id`, `module_type`, `is_active`)

**workflow_steps**: `workflow_definition_id`, `step_order` int, `approver_type`
(`Role`/`SpecificEmployee`), `approver_role_name` varchar(100) null, `approver_employee_id` null,
`min_amount` numeric(18,2) null (the step only applies when the request amount meets or exceeds it).
- FK `workflow_definition_id` → workflow_definitions, `approver_employee_id` → employees
- UQ (`workflow_definition_id`, `step_order`)
- CK `ck_workflow_steps_order_positive`: `step_order > 0`

**workflow_instances**: `workflow_definition_id`, `module_type`, `subject_id` (the LeaveRequest/
Expense/etc. id — no FK, since one engine serves every module), `status`
(`Pending`/`Approved`/`Rejected`), `current_step_order` int.
- FK `workflow_definition_id` → workflow_definitions
- IX (`module_type`, `subject_id`)

**workflow_step_instances**: `workflow_instance_id`, `workflow_step_id`, `step_order` int,
`status` (`Pending`/`Approved`/`Rejected`/`Skipped`), `acted_by_id` null, `acted_at` null.
- FK `workflow_instance_id` → workflow_instances, `workflow_step_id` → workflow_steps,
  `acted_by_id` → employees
- UQ (`workflow_instance_id`, `step_order`)

### Reporting (`Modules/Reporting`)

**report_definitions**: `name` varchar(150), `source_module` (`Employees`/`Attendance`/`Leave`/
`Expenses`/`Payroll`/`Performance`), `selected_fields_json` nvarchar(max) (JSON array of field
names from `ReportFieldCatalog`), `filter_json` nvarchar(max) null (JSON array of
`{"field":...,"value":...}` equality filters, AND'ed).
- UQ (`tenant_id`, `name`)
- `ReportingService.ExportAsync` reads the saved definition, queries the source entity directly
  (no dynamic SQL — fields and filters are validated against a fixed per-module allow-list), and
  streams the result as CSV or an Excel workbook (`ClosedXML`). Scheduled/emailed reports and a
  pre-aggregated analytics warehouse are out of scope — see `docs/roadmap-and-risks.md`.

### Benefits (`Modules/Benefits`)

**benefit_plans**: `name` varchar(150), `plan_type` (`Health`/`Dental`/`Vision`/`Life`/
`Retirement`/`Other`), `description` varchar(1000) null, `employer_cost_per_month`,
`employee_cost_per_month` (both numeric(18,2)), `is_active` bool.
- UQ (`tenant_id`, `name`)
- CK: both costs `>= 0`

**dependents**: `employee_id`, `first_name`/`last_name` varchar(100), `relationship` varchar(50),
`date_of_birth` null.
- FK `employee_id` → employees

**benefit_enrollments**: `employee_id`, `benefit_plan_id`, `dependent_id` null (null = employee-only
coverage), `effective_from`, `effective_to` null, `status` (`Active`/`Waived`/`Terminated`).
- FK `employee_id` → employees, `benefit_plan_id` → benefit_plans, `dependent_id` → dependents
- CK `ck_benefit_enrollments_dates`: `effective_to IS NULL OR effective_to >= effective_from`

### Helpdesk (`Modules/Helpdesk`)

**helpdesk_cases**: `requester_id`, `assignee_id` null, `subject` varchar(250), `description`
varchar(4000) null, `category` varchar(100), `priority` (`Low`/`Medium`/`High`/`Urgent`), `status`
(`Open`/`InProgress`/`Resolved`/`Closed`), `resolved_at` null.
- FK `requester_id` → employees, `assignee_id` → employees

**helpdesk_case_comments**: `case_id`, `author_id`, `body` varchar(4000).
- FK `case_id` → helpdesk_cases, `author_id` → employees

### Surveys (`Modules/Surveys`)

**surveys**: `title` varchar(200), `description` varchar(2000) null, `status`
(`Draft`/`Open`/`Closed`), `opens_on` null, `closes_on` null.
- CK `ck_surveys_dates`: `closes_on IS NULL OR opens_on IS NULL OR closes_on >= opens_on`

**survey_questions**: `survey_id`, `question_order` int, `text` varchar(500), `question_type`
(`Rating`/`Text`/`Enps`).
- UQ (`survey_id`, `question_order`); FK `survey_id` → surveys
- CK `ck_survey_questions_order_positive`: `question_order > 0`

**survey_responses**: `survey_id`, `employee_id`, `submitted_at`. One per (survey, employee) —
`ISurveyService.SubmitResponseAsync` refuses a second response (409).
- UQ (`survey_id`, `employee_id`); FK `survey_id` → surveys, `employee_id` → employees

**survey_answers**: `response_id`, `question_id`, `text_value` varchar(2000) null, `rating_value`
int null (0-10; used for both `Rating` and `Enps` questions).
- UQ (`response_id`, `question_id`); FK `response_id` → survey_responses, `question_id` → survey_questions
- CK `ck_survey_answers_rating_range`: `rating_value IS NULL OR (rating_value >= 0 AND rating_value <= 10)`
- `ISurveyService.GetEnpsAsync` computes eNPS from a survey's `Enps`-type question(s): `(promoters -
  detractors) / total * 100`, where a rating of 9-10 is a promoter and 0-6 a detractor.

### Offboarding (core domain, `Services/` + `Modules/Offboarding`)

Mirrors the existing `onboarding_checklists`/`onboarding_tasks` (themselves auto-created when an
`Offer` is accepted). `offboarding_checklists`/`offboarding_tasks` are auto-created in the same
unit of work as `POST /api/employees/{id}/terminate` setting `employees.termination_date` — see
`ReferenceDataEndpoints.Employees.cs` and `OffboardingService.BuildDefaultChecklist`.

**offboarding_checklists**: `employee_id`, `title` varchar(200).
- FK `employee_id` → employees

**offboarding_tasks**: `checklist_id`, `title` varchar(250), `description` varchar(2000) null,
`assignee_id` null, `due_date` null, `status` (reuses `OnboardingTaskStatus`:
`Pending`/`Completed`/`Skipped`), `completed_at` null.
- FK `checklist_id` → offboarding_checklists, `assignee_id` → employees

### Webhooks (`Modules/Webhooks`)

**webhook_subscriptions**: `event_type` varchar(100) (an exact event name like `expense.approved`,
or `*` for every event), `url` varchar(2000), `secret` varchar(200) (server-generated, 32 random
bytes hex-encoded; returned in full only once, at creation — every other read masks it to
`****<last 4 chars>`), `is_enabled` bool.
- IX (`tenant_id`, `event_type`)

**webhook_delivery_logs**: `subscription_id`, `event_type` varchar(100), `success` bool,
`status_code` int null, `error` varchar(2000) null, `attempted_at`.
- FK `subscription_id` → webhook_subscriptions
- One attempt per event, not retried — a persisted outbox with retry is future hardening, not
  built here (see `docs/roadmap-and-risks.md`). Delivery runs in `PeopleHub.Api`'s
  `WebhookDeliveryBackgroundService`, fed by an in-memory, in-process channel
  (`IDomainEventPublisher.PublishAsync` → `WebhookChannel`) — queued events are lost on process
  restart.
- Every delivery is HMAC-SHA256-signed (`X-PeopleHub-Signature` header, hex-encoded, keyed by the
  subscription's `secret`) so a receiver can verify the payload actually came from PeopleHub.
- Today only `ExpenseService` raises domain events (`expense.submitted`/`approved`/`rejected`/
  `reimbursed`) — the same four points `INotificationPublisher` already instruments. No other
  module publishes yet; adding one is a call-site change (see `IDomainEventPublisher`), not new
  infrastructure.

## Concurrency tokens

Twelve tables are optimistic-concurrency protected: `leave_balances`, `payroll_runs`,
`payslips`, `expenses`, `timesheets`, `employees`, `assets`, `leave_requests`, plus (from
`ModulesSchemaExtension`) `tasks`, `performance_reviews`, `goals`, `review_cycles`. They implement
the `IVersioned` marker interface.

A shadow `row_version` column (SQL Server `rowversion`) is added to each one by
`PeopleHubDbContext.ApplySqlServerMapping`, never a CLR property on the entity. EF adds
`WHERE row_version = @original` to updates and throws `DbUpdateConcurrencyException` when no row
matches. `VersionTokenExtensions` reads/writes the token via the shadow property so calling code
never references the column name directly.

The `TierOneConcurrencyAndCancellation` migration adds `row_version` to `employees`, `assets` and
`leave_requests`, plus the `cancelled_*` columns and FK on `leave_requests`.

The plain index on `payroll_runs` (`period_start`, `period_end`) was redundant with the partial unique
index `ux_payroll_runs_period_active`; its configuration was removed. EF never emitted it in
`InitialCreate` (same columns as the named unique index), so no `DROP INDEX` was needed.

Services convert `DbUpdateConcurrencyException` into retries and, after 5 attempts,
`ConcurrencyRetryExhaustedException`; a retry that finds the state changed raises
`InvalidStateTransitionException`. Asset and leave operations also reject unknown or non-Active
employees (`EntityNotFoundException` / `EmployeeNotActiveException`).

`TransactionRunner` retries the unit of work when this exception happens. The
test `TwoContextsUpdatingSameBalance_SecondGetsDbUpdateConcurrencyException`
covers it.

## JSONB columns

Three columns: `notifications.payload`, `audit_logs.old_values`,
`audit_logs.new_values`. In C# they are `string?` holding a JSON document.

Why: these hold data whose shape differs per notification type or per audited
entity, so a fixed column set would not fit. This reason is inferred from how the
columns are used; the code does not state it. No query reads inside the JSON, and
no JSON index exists. The master spec says to avoid unnecessary JSONB, so keep this
list short.

On SQL Server these three columns become `nvarchar(max)`.

## Money and number types

| Kind | Database type | Used by |
| --- | --- | --- |
| Money | `numeric(18,2)` | salary, allowances, deductions, payroll totals, payslip amounts, expense amount, project budget, asset purchase cost |
| Rate / percent | `numeric(9,4)` | `tax_rate`, `allocation_percent`, `progress_percent` |
| Days | `numeric(6,2)` | leave balances, leave request days, leave type default |
| Hours | `numeric(6,2)` | timesheet hours, task estimate |
| Rating | `numeric(4,2)` | performance review rating |
| Currency code | `char(3)` | `salary_structures.currency`, `expenses.currency` (the C# default is `"USD"`) |

No floating-point types are used for money. `PayrollCalculator` rounds each
payslip component to 2 decimal places (away from zero) before it computes net pay.
The test `Decimal_RoundTripsThroughNumeric18_2` checks the round trip.

Gaps: `projects.budget` and `assets.purchase_cost` have no currency column.

## Changing the schema

1. Edit the entity and its configuration.
2. Add a migration: see [deployment-and-recovery.md](deployment-and-recovery.md#migrations).
3. The test `Migrations_HaveNoPendingModelChanges` fails if the snapshot and the
   model disagree.
