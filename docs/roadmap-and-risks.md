# Roadmap and risks

Compares the repo with the master spec (`PEOPLEHUB 360 ENTERPRISE HRMS PROJECT MASTER PROMPT`,
kept outside the repo). Re-checked against the code on 2026-12-03. **Built** means code exists
and the service layer has tests; "web page" means a page exists in `web/` that was not
verified in a browser here. The repo is partway through a multi-tenant SaaS conversion (see
`docs/architecture.md` "Multi-tenancy"); Phase 0 (SQL Server only), Phase 1 (tenants, real login,
tenant isolation), Phase 2 (configurable leave policies, shifts, a generic workflow engine,
custom fields — schema and services only, see below), Phase 3 (a report builder + CSV/Excel
export) and Phase 4 (Benefits, Helpdesk, Surveys, Offboarding, org chart, Webhooks — see below)
are done. Billing/entitlements is the one remaining phase, not started.

## What is built

| Area | State |
| --- | --- |
| Foundation | .NET 10 API, EF Core on SQL Server, Serilog, problem details, correlation ids, security headers, rate limiting, CORS, health checks, Swagger, JWT behind `Auth__Enabled`, Next.js web app |
| Multi-tenancy + RBAC | Every table carries `tenant_id`, enforced by an EF Core global query filter (`PeopleHubDbContext.ApplyTenantQueryFilters`); `Tenant`/`UserAccount`/`Role`/`Permission`/`RolePermission` tables. Tenant signup (`POST /api/tenants`) seeds four default roles + an Admin user; an Admin can create further custom roles and edit any role's permission grants (`/api/tenants/{id}/roles`). Authorization is permission-based end to end — routes require a `Permission` catalog code, resolved per request from the caller's role grants (`IPermissionResolver`, ~30s cache) — not the raw JWT role claim. The web app mirrors this: `GET /api/me` resolves the caller's permissions, and nav/page visibility (`web/lib/nav.ts`, `useAuth().can()`) is driven by the same codes, including a `/admin/roles` management screen. See `docs/database.md` "Identity and tenancy". |
| Configurability | `LeavePolicy` (accrual/carry-forward per leave type + designation), `ShiftPattern`/`EmployeeShiftAssignment`, a generic `CustomFieldDefinition`/`CustomFieldValue` pair (Employee/Project/Asset), and a tenant-configurable multi-step `IWorkflowEngine` (role- or specific-employee approvers, amount thresholds). All CRUD + tested in isolation; **none are read by the existing Leave/Expense/Payroll/Recruitment/Attendance services yet** — see "Not built". |
| Reporting | `ReportDefinition` + `IReportingService` (`Modules/Reporting`): pick a source module (Employees, Attendance, Leave, Expenses, Payroll, Performance), fields from a fixed per-module allow-list, equality filters; export as CSV or Excel. Web page at `/reports`. Scheduled/emailed reports and an analytics warehouse are not built — see "Not built". |
| Benefits, Helpdesk, Surveys | Benefit plans/dependents/enrollments; helpdesk cases with comments; surveys with eNPS. Full CRUD + tested; no web pages yet (API/data model only) — see "Not built". |
| Offboarding + org chart | `OffboardingChecklist`/`Task` mirror onboarding and auto-create when an employee is terminated (same pattern as onboarding auto-creating on offer acceptance). `GET /api/org-chart` builds the manager-hierarchy tree; web page at `/org-chart`. |
| Webhooks | Tenant-managed subscriptions (`/api/webhooks`), HMAC-signed delivery via a background worker. Only `ExpenseService` raises events so far (submitted/approved/rejected/reimbursed) — see "Not built" for the gap. |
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

- **Password reset / lockout / MFA.** Still none of these — `UserAccount` has hashed passwords and
  that's it.
- **"Role held at the time" audit trail.** `AuditLog` captures the actor id on every write (for
  free, via the existing interceptor); it does not snapshot which role/permissions that actor held
  at that moment, only their current ones if you look them up later.
- **Entra ID or any identity provider.** Login is a tenant-scoped `UserAccount` table (hashed
  passwords), not a configuration-based dev store anymore, but still not a real identity provider —
  no refresh tokens, lockout, MFA or password reset.
- **Billing/entitlements/branding.** No plan tiers, usage metering, or per-tenant white-labeling.
- **Workflow engine is not wired to any module.** `IWorkflowEngine` is a fully working, tested
  multi-step approval chain, but `LeaveService`, `ExpenseService`, `PayrollService` and the
  recruitment offer flow still use their original single-approver checks. Starting an instance for
  a module with no definition correctly returns null (no enforcement), so wiring one module in
  later is a call-site change, not new infrastructure — but it hasn't been done for any of them.
- **LeavePolicy and ShiftPattern are not read by anything.** `ILeavePolicyService` and
  `IShiftService` are CRUD-only; `LeaveService`'s balance calculation still applies the fixed
  weekday/holiday exclusion rule regardless of any configured policy, and `AttendanceService` has
  no concept of a shift when judging a check-in.
- **CustomFieldValue has no UI.** The API and data model exist; no web page surfaces custom fields
  on the Employee/Project/Asset forms yet.
- **Scheduled/emailed reports and an analytics warehouse.** The report builder (`/api/reports`) is
  on-demand export only (CSV/Excel), queried live against the OLTP tables — no cron, no email
  delivery (there's no real email channel to deliver to yet), no pre-aggregated summary tables.
- **Webhooks only cover Expenses.** `IDomainEventPublisher` is called from `ExpenseService` only
  (the one module that already called `INotificationPublisher`, so the integration points were
  real rather than assumed). Leave/Payroll/Recruitment/Attendance raise no domain events yet;
  adding one is a call-site change (see `docs/architecture.md` "New modules"), not new
  infrastructure, but it hasn't been done for them.
- **Webhook delivery has no retry or durable outbox.** One attempt per event, logged either way;
  a delivery queued in memory is lost if the API process restarts before it's sent. Fine for a
  demo/sample; not for a dependency anyone relies on.
- **Benefits/Helpdesk/Surveys have no web pages.** The API and data model are complete and
  tested; nothing in `web/` surfaces them yet (same gap as `CustomFieldValue` in Phase 2).
- **`/api/v1` versioning.** Routes are unversioned `/api/...`.
- **Hangfire or any job framework.** One optional hosted service that only logs stale timesheets.
- **FluentValidation.** Validation is DataAnnotations plus checks in services.
- **Mobile apps** (React Native) and shared `packages/`.
- **The monorepo restructure** (`backend/`, `frontend/`, `packages/`, separate Application, Domain, Infrastructure and Contracts projects). One `PeopleHub.Data` project holds entities and services.
- **Payroll components and periods.** No salary components, payroll approvals, overtime, bonuses, proration or immutable finalized snapshots; runs are created directly as `Completed`.
- **Leave approvals.** `LeavePolicy` tables exist (see "Configurability" above) but aren't consumed; approval is still a single role check, not the new `IWorkflowEngine`.
- **Asset categories.** `assets.category` is free text.
- **Org hierarchy rules.** Only `employees.manager_id`; no circular-manager check, locations or reporting relationships.
- **A file store.** Documents (`storage_reference`) and expense receipts (`receipt_reference`) are references only; nothing is uploaded or stored.
- **Real email or push delivery.** Notification channels are a logging stub.
- **Time zones, payments** (`Paid` payslips are never set), TLS termination and secrets management.
- **Tests for auth, rate limiting and CORS**, and web tests.

## Known risks

- **Still dev-grade login.** Passwords are hashed now, but there's no lockout, refresh token or
  password-change flow. With `Auth__Enabled=false` (the default) every endpoint is open; do not
  expose it, including a public Codespace port. Services still receive actor ids from request DTOs
  on some routes.
- **Tenant bootstrap is unauthenticated by design.** `POST /api/tenants` is anonymous (there's no
  tenant to be a member of yet). Anyone who can reach the API can create a tenant. Rate-limit or
  gate this endpoint before exposing it publicly.
- **TS-1 pre-check.** The `TimesheetReviewAndPositiveHours` migration fails if any `timesheet_entries.hours <= 0`. Run the query in [database.md](database.md#upgrading-databases-that-already-have-data) first.
- **Data-cleanup migrations are untested on populated data.** `TimesheetUniquenessAndCaseParity` merges duplicate timesheet entries (archiving the removed rows) and normalizes employee email and code case. Tests run on empty databases. Back up and rehearse on a copy.
- **Cross-year leave refund and holiday lookup.** Leave days are split across years, but cancelling an approved request recomputes the split from the holidays that exist at cancel time. If holidays changed after approval, the refund can differ from the deduction.
- **Net pay can be negative.** `Net = Gross - Deductions - Tax`; tax is floored at zero but net is not, so deductions above gross give a negative payslip. Decide whether to reject or floor it.
- **Shared rate-limit bucket.** The web server proxies all browser traffic, so the API sees one IP and all web users share the 300 requests per minute bucket. Raise the limit or forward the client IP.
- **The suite is as proven as its CI job.** Check for a green `test` run.
- **Audit log** covers EF writes only; reads are not audited and nothing prunes the table.
- **Currency is partial.** Payroll runs, payslips, project budgets and asset costs carry none, so totals cannot be summed across currencies.
- **Salary structure periods can overlap;** the service takes the latest `effective_from`.
- **Seed data is for demos.** Never enable `Seed__Enabled` on a database with real data.

## Where the spec and the repo disagree

| Spec says | Repo does |
| --- | --- |
| PostgreSQL only | SQL Server only (approved; dropped the earlier dual-provider setup for simplicity/performance). |
| Overnight shifts | One attendance row per employee per date; the owning date of a night shift is undefined. |
| Avoid unnecessary JSONB | `notifications.payload`, `audit_logs.old_values` and `new_values` are `nvarchar(max)` JSON documents. |
| Payroll approvals, no real payments | Runs complete immediately; nothing marks payslips `Paid`. |
| Single-tenant HRMS | Multi-tenant: every table carries `tenant_id`, enforced by an EF Core global query filter. |

## Suggested order

1. Turn auth on by default outside development; add refresh tokens, lockout and a password-change
   flow on top of the new `UserAccount` table.
2. Add API tests with auth enabled (including the permission-based policies and custom-role CRUD),
   plus rate limiting and CORS.
3. Forward client IP from web to API; add TLS in front.
4. Decide payroll rules (negative net, approvals, components), then wire `IWorkflowEngine` into
   one module at a time (Leave first — swap `ApproveAsync`'s single-approver check for
   `StartAsync`/`AdvanceAsync`, falling back to today's behavior when no workflow is configured).
5. Have `LeaveService`'s balance calculation consult `ILeavePolicyService.GetApplicablePolicyAsync`
   instead of the fixed accrual assumption; have `AttendanceService` consult `IShiftService` for
   late/early judgments.
6. Add a file store, then real notification delivery.
7. Rehearse the data-cleanup migrations on a copy of production data before any upgrade.
8. Wire `IDomainEventPublisher` into Leave/Payroll/Recruitment/Attendance so webhooks cover more
   than Expenses; add retry/a durable outbox for webhook delivery.
9. Build web pages for Benefits, Helpdesk and Surveys.
10. Continue the SaaS plan (`investigations/` or the session that planned this): scheduled/emailed
    reports and an analytics warehouse once a real email channel exists, then
    billing/entitlements/white-labeling.
