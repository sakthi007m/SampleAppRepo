# Roadmap and risks

Compares the repo with the master spec (`PEOPLEHUB 360 ENTERPRISE HRMS PROJECT MASTER PROMPT`,
kept outside the repo). Re-checked against the code on 2026-12-02. **Built** means code exists
and the service layer has tests; "web page" means a page exists in `web/` that was not
verified in a browser here.

## What is built

| Area | State |
| --- | --- |
| Foundation | .NET 8 API, EF Core on PostgreSQL (default) and SQL Server with separate migrations (5 each), compose profiles, Serilog, problem details, correlation ids, security headers, rate limiting, CORS, health checks, Swagger, JWT behind `Auth__Enabled`, Next.js web app |
| Employees and reference data | Departments, designations, employees (ETag and If-Match), projects and assignments |
| Attendance | Check-in/out, daily, monthly and history views, corrections with review, report, holidays |
| Leave | Types, requests, approve, reject, cancel, balances; working days exclude weekends and holidays |
| Work | Timesheets; tasks with board, comments, activity, priority and status rules |
| Payroll | Salary structures, runs, payslips (one run per period) |
| Expenses | Submit, approve, reject, reimburse with idempotency key, history, reports |
| Performance | Goals, review cycles, reviews with self-assessment, feedback, finalize, acknowledge |
| Notifications | In-app notifications, per-employee preferences |
| Recruitment | Job openings, candidates, applications, interviews, offers, onboarding tasks, documents (metadata) |
| Dashboards | HR, finance, employee and manager summaries |
| Assets | Assign and return |
| Operations | Audit trail, backup and restore scripts, CI per provider, demo seeding |

## Not built

Be careful not to assume any of these exist:

- **RBAC tables and permissions.** Four fixed roles in a JWT claim; no user, role or permission tables.
- **Entra ID or any identity provider.** Login is a configuration-based dev store.
- **`/api/v1` versioning.** Routes are unversioned `/api/...`.
- **Hangfire or any job framework.** One optional hosted service that only logs stale timesheets.
- **FluentValidation.** Validation is DataAnnotations plus checks in services.
- **Mobile apps** (React Native) and shared `packages/`.
- **The monorepo restructure** (`backend/`, `frontend/`, `packages/`, separate Application, Domain, Infrastructure and Contracts projects). One `PeopleHub.Data` project holds entities and services.
- **Payroll components and periods.** No salary components, payroll approvals, overtime, bonuses, proration or immutable finalized snapshots; runs are created directly as `Completed`.
- **Leave policies and approvals.** No accrual or policy tables, no approval hierarchy; approval is a role check.
- **Asset categories.** `assets.category` is free text.
- **Org hierarchy rules.** Only `employees.manager_id`; no circular-manager check, locations or reporting relationships.
- **A file store.** Documents (`storage_reference`) and expense receipts (`receipt_reference`) are references only; nothing is uploaded or stored.
- **Real email or push delivery.** Notification channels are a logging stub.
- **Time zones, payments** (`Paid` payslips are never set), TLS termination and secrets management.
- **Tests for auth, rate limiting and CORS**, and web tests.

## Known risks

- **Dev-only login.** Plaintext config passwords, no hashing, lockout, refresh or user table. With `Auth__Enabled=false` (the default) every endpoint is open; do not expose it, including a public Codespace port. Services still receive actor ids from request DTOs on some routes.
- **TS-1 pre-check.** The `TimesheetReviewAndPositiveHours` migration fails if any `timesheet_entries.hours <= 0`. Run the query in [database.md](database.md#upgrading-databases-that-already-have-data) first.
- **Data-cleanup migrations are untested on populated data.** `TimesheetUniquenessAndCaseParity` merges duplicate timesheet entries (archiving the removed rows) and normalizes employee email and code case. Tests run on empty databases. Back up and rehearse on a copy.
- **Cross-year leave refund and holiday lookup.** Leave days are split across years, but cancelling an approved request recomputes the split from the holidays that exist at cancel time. If holidays changed after approval, the refund can differ from the deduction.
- **Net pay can be negative.** `Net = Gross - Deductions - Tax`; tax is floored at zero but net is not, so deductions above gross give a negative payslip. Decide whether to reject or floor it.
- **Shared rate-limit bucket.** The web server proxies all browser traffic, so the API sees one IP and all web users share the 300 requests per minute bucket. Raise the limit or forward the client IP.
- **SQL Server is as proven as its CI job.** Check for a green `test (SqlServer)` run.
- **Audit log** covers EF writes only; reads are not audited and nothing prunes the table.
- **Currency is partial.** Payroll runs, payslips, project budgets and asset costs carry none, so totals cannot be summed across currencies.
- **Salary structure periods can overlap;** the service takes the latest `effective_from`.
- **Seed data is for demos.** Never enable `Seed__Enabled` on a database with real data.

## Where the spec and the repo disagree

| Spec says | Repo does |
| --- | --- |
| PostgreSQL only | Dual provider (approved). Every model change needs two migrations; CI's drift job enforces it. |
| Overnight shifts | One attendance row per employee per date; the owning date of a night shift is undefined. |
| Avoid unnecessary JSONB | `notifications.payload`, `audit_logs.old_values` and `new_values` are JSONB (`nvarchar(max)` on SQL Server). |
| Payroll approvals, no real payments | Runs complete immediately; nothing marks payslips `Paid`. |

## Suggested order

1. Turn auth on by default outside development; replace the dev user list with a real provider and user table.
2. Add API tests with auth enabled, plus rate limiting and CORS.
3. Forward client IP from web to API; add TLS in front.
4. Decide payroll rules (negative net, approvals, components) and leave policies.
5. Add a file store, then real notification delivery.
6. Rehearse the data-cleanup migrations on a copy of production data before any upgrade.
