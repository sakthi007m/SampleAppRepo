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
The PostgreSQL migration is
`src/PeopleHub.Data.Migrations.Postgres/20261202083953_InitialCreate.cs`. It creates 26 tables; `ModulesSchemaExtension` (both providers) adds 12 more.
The SQL Server migration is in `src/PeopleHub.Data.Migrations.SqlServer/Migrations/`.

Column names below are the snake_case names in the database.

## Upgrading databases that already have data

- **`TimesheetReviewAndPositiveHours` (TS-1).** That migration replaces `hours >= 0 AND hours <= 24` with
  `hours > 0 AND hours <= 24`. It cannot be edited, and it fails if any entry has `hours = 0` (the old rule
  allowed 0). Run this pre-check on the target database before `dotnet ef database update`; delete or fix every
  row it returns (the service already refuses 0 hours, so these rows are legacy):
  `SELECT id, timesheet_id, work_date FROM timesheet_entries WHERE hours <= 0;`
  A database that already passed that migration needs nothing.
- **`TimesheetUniquenessAndCaseParity`** (new, safe on existing data). It adds `timesheets.first_submitted_at`
  (back-filled from `submitted_at`) and two partial unique indexes on `timesheet_entries`:
  `ux_timesheet_entries_no_task` on `(timesheet_id, project_id, work_date) WHERE task_id IS NULL` and
  `ux_timesheet_entries_task` on `(timesheet_id, project_id, task_id, work_date) WHERE task_id IS NOT NULL`
  (partial indexes instead of `NULLS NOT DISTINCT`, so PostgreSQL before 15 and SQL Server behave the same).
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
  `OnboardingTaskStatus` (`Pending`, `Completed`, `Skipped`). On SQL Server it adds a `row_version` column to
  `tasks`, `performance_reviews`, `goals` and `review_cycles`; PostgreSQL uses `xmin`. It drops
  `ix_tasks_assignee_id` and `ix_tasks_project_id`, replaced by composite indexes.
- Employee `email` (lower-case) and `code` (upper-case) are normalized on every save, so uniqueness is
  case-insensitive on both providers.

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

## Tables

`UQ` = unique index. `IX` = plain index. `CK` = check constraint.
"FK" lists the column and the table it points to.

### Organization and people

**departments**: `name` varchar(150), `description` varchar(1000) null.
- UQ `name`

**designations**: `title` varchar(150), `level` int.
- UQ `title`
- CK `ck_designations_level_nonnegative`: `level >= 0`

**employees**: `code` varchar(30), `first_name` / `last_name` varchar(100), `email` varchar(320),
`phone` varchar(30) null, `date_of_birth` null, `hire_date`, `termination_date` null, `status` (versioned).
- FK `department_id` → departments, `designation_id` → designations, `manager_id` → employees (null, self-reference)
- UQ `email`, UQ `code`; IX `status`
- CK `ck_employees_termination_after_hire`: `termination_date IS NULL OR termination_date >= hire_date`

**attendance**: `employee_id`, `date`, `check_in` null, `check_out` null (both timestamptz), `status`.
- FK `employee_id` → employees
- UQ (`employee_id`, `date`): one row per employee per day. IX `status`
- CK `ck_attendance_checkout_after_checkin`: `check_out IS NULL OR check_in IS NULL OR check_out >= check_in`

### Leave

**leave_types**: `name` varchar(100), `default_days_per_year` numeric(6,2), `is_paid` bool.
- UQ `name`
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
- UQ `code`; IX `status`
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
- **Partial unique index** `ux_payroll_runs_period_active` on (`period_start`, `period_end`) `WHERE "status" <> 'Cancelled'`.
  Only one non-cancelled run per period. A cancelled run does not block a new one.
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
  `WHERE "cycle_id" IS NOT NULL`

**review_cycles** (versioned): `name` varchar(100), `period_start`, `period_end`, `self_assessment_due_on`,
`manager_review_due_on`.
- UQ `name`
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
- UQ `email`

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
- UQ `tag`; IX `status`
- CK `ck_assets_cost_nonnegative`: `purchase_cost >= 0`

**asset_assignments**: `asset_id`, `employee_id`, `assigned_at`, `returned_at` null, `notes` varchar(1000) null.
- FK `asset_id` → assets, `employee_id` → employees
- IX (`employee_id`, `assigned_at`); IX `asset_id`
- **Partial unique index** `ux_asset_assignments_asset_open` on `asset_id` `WHERE "returned_at" IS NULL`.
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
- UQ `date`

### System

**notifications**: `recipient_id`, `type` varchar(100), `title` varchar(250), `message` varchar(2000) null,
`is_read` bool, `read_at` null, `payload` jsonb null.
- FK `recipient_id` → employees
- IX (`recipient_id`, `is_read`); IX (`recipient_id`, `created_at`)

**notification_preferences**: `employee_id`, `type` varchar(100) (type prefix such as `expense.`; `*` = default),
`in_app_enabled` bool, `email_enabled` bool, `push_enabled` bool.
- FK `employee_id` → employees; UQ (`employee_id`, `type`)

**audit_logs**: `actor_id` uuid null, `entity_name` varchar(100), `entity_id` varchar(100), `action` varchar(50),
`old_values` jsonb null, `new_values` jsonb null. No `updated_at`.
- IX `created_at`; IX (`entity_name`, `entity_id`)
- `actor_id` is **not** a foreign key, on purpose: log rows must survive any change to employee data.
- Nothing in the code writes to this table yet.

## Concurrency tokens

Twelve tables are optimistic-concurrency protected: `leave_balances`, `payroll_runs`,
`payslips`, `expenses`, `timesheets`, `employees`, `assets`, `leave_requests`, plus (from
`ModulesSchemaExtension`) `tasks`, `performance_reviews`, `goals`, `review_cycles`. They implement `IVersioned`.

- **PostgreSQL:** the `Version` property maps to the system column `xmin`. There is
  no extra column to maintain. EF adds `WHERE xmin = @original` to updates and
  throws `DbUpdateConcurrencyException` when no row matches.
- **SQL Server (in progress):** `Version` is ignored and a shadow `row_version`
  column (`rowversion`) is used instead. `VersionTokenExtensions` hides the
  difference for code that needs to read or set the token.

The migration file lists `xmin` as a column of type `xid`, but the SQL generated by
`dotnet ef migrations script` contains no `xmin` column. PostgreSQL provides it on
every table already. On SQL Server the `TierOneConcurrencyAndCancellation` migration adds
`row_version` to `employees`, `assets` and `leave_requests`; the Postgres one adds only the
`cancelled_*` columns and FK (no DDL is needed for `xmin`).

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
