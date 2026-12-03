# Architecture

This page describes what is in the repo. For what is missing, see
[roadmap-and-risks.md](roadmap-and-risks.md).

PeopleHub 360 is an ASP.NET Core (.NET 8) API on SQL Server, plus a Next.js web app in `web/`
that proxies to the API. There is no mobile app.

## Projects

Listed in `PeopleHub.sln` (except `web/`, which is a Node project).

| Project | Path | What it holds |
| --- | --- | --- |
| `PeopleHub.Api` | `src/PeopleHub.Api` | Host: Serilog, auth, rate limiting, CORS, Swagger, health checks, minimal-API endpoints, hosted services (seeding, a reminder job), the optional migration step. |
| `PeopleHub.Data` | `src/PeopleHub.Data` | EF Core `PeopleHubDbContext`, entities, table configuration, SQL Server mapping, the audit interceptor, the demo data seeder, the core business services (leave, payroll, assets, timesheets) and the feature modules under `Modules/`. |
| `PeopleHub.Data.Migrations.SqlServer` | `src/PeopleHub.Data.Migrations.SqlServer` | EF Core migrations for SQL Server and its design-time factory. |
| `PeopleHub.IntegrationTests` | `tests/PeopleHub.IntegrationTests` | xUnit tests against a real database. See [testing.md](testing.md). |
| `web` | `web` | Next.js (App Router, TypeScript, Tailwind) frontend. |

The migrations project references `PeopleHub.Data`; `PeopleHub.Api` and the tests reference both.

Inside `PeopleHub.Data`:

| Folder | Purpose |
| --- | --- |
| `Entities/` | Plain classes and enums. No navigation properties. |
| `Configurations/` | One `IEntityTypeConfiguration` per table. |
| `Providers/` | Error classifier, concurrency-token helper, connection options. |
| `Interceptors/` | `AuditSaveChangesInterceptor` and `ICurrentActor`. |
| `Seed/` | `DemoDataSeeder`. |
| `Services/` | Leave, payroll, asset and timesheet services, `TransactionRunner`, domain exceptions, paging helper. |
| `Modules/` | One folder per feature module, each with services, models and a `...Module.cs` DI registration: `Attendance` (check-in, corrections, holidays, shift patterns), `Tasks` (comments, activity, priority), `Expenses` (history, idempotency keys), `Performance` (goals, cycles, reviews), `Notifications` (preferences, a logging-only channel), `Recruitment` (openings, candidates, applications, interviews, offers, onboarding, documents), `Dashboards`, `Identity` (tenants, users), `CustomFields` (Employee/Project/Asset extra fields), `Workflows` (generic multi-step approval engine, see "Configurability"), `Reporting` (report builder + CSV/Excel export), `Benefits` (plans, dependents, enrollments), `Helpdesk` (cases, comments), `Surveys` (questions, responses, eNPS), `Offboarding` (mirrors onboarding, auto-created on termination), `Webhooks` (subscriptions, signed delivery). |

Endpoints live in `PeopleHub.Api/Endpoints` (core areas) and `Endpoints/Modules` (the module
areas). The API exposes 131+ paths and 175+ operations (growing across the SaaS conversion;
Swagger has the exact count). There are seven migrations, the latest being
`BenefitsHelpdeskSurveysOffboardingWebhooks`.

The spec asks for separate `Application`, `Domain`, `Infrastructure` and `Contracts`
projects. They do not exist. Entities, data access and services share
`PeopleHub.Data`.

## Runtime topology

```
browser -> web (Next.js, :3000) --/api/* rewrite--> api (:8080) -> database
browser ------------------------ /swagger, /health ->  api
```

- The browser talks only to the web origin. `web/next.config.mjs` rewrites `/api/*` to
  `API_BASE_URL` (default `http://localhost:8080`). Next.js evaluates the rewrite when
  it builds, so the compose file passes `API_BASE_URL` as a build argument too.
- In compose, the `api` service carries the network alias `api`; `web` targets
  `http://api:8080`.

## Request flow

```
HTTP -> Kestrel (8080 in the container)
     -> CorrelationIdMiddleware -> SecurityHeadersMiddleware
     -> exception handler (problem details) -> Serilog request logging
     -> CORS -> rate limiter -> Swagger
     -> authentication -> authorization
     -> endpoint (minimal API)
```

Source: `src/PeopleHub.Api/Program.cs`. `/health*` is anonymous and exempt from rate
limiting. Business rule failures are `PeopleHubDomainException` subclasses mapped to
problem details by `ApiExceptionHandler` (see [api.md](api.md#errors)).

### How a service call works

The leave, payroll, asset and timesheet services, and the transactional module services
(attendance, expenses, performance, recruitment), run their work through
`TransactionRunner.ExecuteAsync`:

1. Clear the change tracker and open a transaction.
2. Run the work.
3. On `DbUpdateConcurrencyException`, or a database error classified as
   retryable (deadlock or serialization failure), roll back and retry. Up to 5
   attempts, with a short growing delay. After that it throws
   `ConcurrencyRetryExhaustedException`.
4. Any other error rolls back and is rethrown.

Isolation: approve or cancel leave uses `ReadCommitted`; payroll runs and asset
assign/return use `Serializable`. Timesheet draft creation and entry removal use `ReadCommitted`; adding or updating an entry uses `Serializable`.

## Multi-tenancy

Every business table carries a `tenant_id` (see `Entities/Common.cs` `Entity` base class) enforced
by an EF Core global query filter applied to every `Entity`-derived type in
`PeopleHubDbContext.ApplyTenantQueryFilters` — not a per-service `WHERE` clause, so a new module
gets tenant isolation for free. The filter compares against `ICurrentTenantService.TenantId`,
resolved from the JWT `tenant_id` claim once authenticated, or the `X-Tenant-Id` header before
authentication (login, tenant signup). `Tenant` and the global `Permission` catalog are the only
non-tenant-scoped tables (`GlobalEntity`). New rows are stamped with the ambient tenant
automatically on insert (`PeopleHubDbContext.ApplyAuditTimestamps`) unless the caller already set
`TenantId` explicitly, which tenant bootstrap does since it runs before any tenant context exists.

## Configurability

Four tenant-configurable capabilities, built additively (no existing module's behavior changed):

- **`LeavePolicy`** (`Services/LeavePolicyService.cs`, core domain) — accrual/carry-forward rules
  per leave type, optionally narrowed to a designation.
- **`ShiftPattern`/`EmployeeShiftAssignment`** (`Modules/Attendance`) — named shifts and per-employee
  date-ranged assignments.
- **`CustomFieldDefinition`/`CustomFieldValue`** (`Modules/CustomFields`) — a generic (definition,
  value) pair reused across Employee/Project/Asset instead of a bespoke column per field per table;
  `CustomFieldValue.EntityId` has no FK on purpose, since it points at whichever table the field's
  `EntityType` names.
- **`IWorkflowEngine`** (`Modules/Workflows`) — a tenant-defined, ordered, multi-step approval chain
  (role- or specific-employee approvers, optional amount thresholds) usable by any module.
  `StartAsync` returns null when the tenant has no active definition for that module, so a caller
  can fall back to its existing behavior with no special-casing.

**None of these are called by the existing Leave/Expense/Payroll/Recruitment/Attendance services.**
They're a deliberate, flagged scope cut: rewiring four services' approval logic in the same pass
that introduced the engine would have put ~300 existing tests at risk for no immediate behavior
change (a tenant that hasn't configured anything would see identical behavior either way). See
`docs/roadmap-and-risks.md` "Not built" for the wiring work still open.

## Reporting

`Modules/Reporting` (`ReportDefinition` + `IReportingService`) lets a tenant pick a source module
(Employees, Attendance, Leave, Expenses, Payroll or Performance), a set of fields from that
module's fixed `ReportFieldCatalog` allow-list, and equality filters, save it, and export it on
demand as CSV or Excel (`ClosedXML`). Deliberately **not** a generic dynamic query builder: fields
and filters are validated against the allow-list before a single row is queried, so there is no
arbitrary-column or SQL-injection surface, at the cost of only reporting on the fields the catalog
lists. Scheduled/emailed reports and a pre-aggregated analytics warehouse are out of scope (both
need a real email channel / background job framework that don't exist) — see
`docs/roadmap-and-risks.md`.

## New modules (Benefits, Helpdesk, Surveys, Offboarding, org chart, Webhooks)

- **Benefits** (`Modules/Benefits`) — benefit plans, dependents, enrollments (employee-only or
  with a dependent), standard CRUD.
- **Helpdesk** (`Modules/Helpdesk`) — cases with priority/status/assignment and comments, modeled
  on the existing Tasks module's shape.
- **Surveys** (`Modules/Surveys`) — questions, one response per (survey, employee), and eNPS
  computed from a dedicated `Enps` question type (`(promoters - detractors) / total * 100`).
- **Offboarding** (`Services/OffboardingService.cs` + `Modules/Offboarding`) — mirrors the
  existing `OnboardingChecklist`/`OnboardingTask` (which `ApplicationService` already
  auto-creates when an `Offer` is accepted). `OffboardingService.BuildDefaultChecklist` is called
  the same way, from `POST /api/employees/{id}/terminate`, in the same unit of work as the
  termination itself.
- **Org chart** — no new entities; `GET /api/org-chart` builds a tree from the existing
  `Employee.ManagerId` in one query, with a visited-set guard against a manager cycle (the schema
  doesn't prevent one — see `docs/roadmap-and-risks.md` "Org hierarchy rules").
- **Webhooks** (`Modules/Webhooks` + `PeopleHub.Api/Infrastructure/WebhookDeliveryBackgroundService`)
  — `IDomainEventPublisher.PublishAsync(eventType, payload)` enqueues to an in-memory
  `WebhookChannel`; a `BackgroundService` consumes it, looks up enabled subscriptions matching
  that event type (or `*`) **for the originating tenant** (captured at publish time, since the
  background worker runs outside any request and has no ambient tenant of its own — it uses
  `IgnoreQueryFilters()` plus an explicit `TenantId` match), and POSTs an HMAC-SHA256-signed
  payload, logging the outcome. One attempt per event, not retried, and not durable across a
  restart — a persisted outbox is future hardening (see `docs/roadmap-and-risks.md`). Unlike
  `INotificationPublisher` (which writes synchronously, in its own DB scope, inside the request),
  webhook delivery is an outbound call to a third party and so is pushed to the background instead
  — it must never block the request that raised the event. Today only `ExpenseService` raises
  events, at the same four points it already calls `INotificationPublisher`
  (`expense.submitted`/`approved`/`rejected`/`reimbursed`); no other module publishes yet.

## Authentication and authorization

`Auth__Enabled` (default false) switches JWT bearer authentication on. When off, every
policy passes and endpoints are open; when on, a fallback policy requires a signed-in
user and endpoints apply `Authenticated`, `ManagerOrAbove`, `HrOrAdmin` or `AdminOnly`.
Credentials live in the `UserAccount` table (`Modules/Identity`), scoped to a tenant and a `Role`;
login (`POST /api/auth/login`) takes a tenant slug + email + password. A `Permission` catalog and
per-role `RolePermission` grants exist (seeded per tenant on creation) but are not yet wired into
the authorization policies, which still check the JWT role claim — a deliberate scope cut, not an
oversight. Details in [api.md](api.md#authentication).

## Concurrency and errors

Many entities (employees, assets, tasks, goals, reviews, review cycles, leave, payroll,
timesheets, expenses) implement `IVersioned` (SQL Server `row_version`).
Employees, assets and tasks expose it as an `ETag`, and `If-Match` is
checked in the endpoint (428 missing, 412 stale); performance records use a version
parameter and answer 409. Paged lists return `{ items, total, page, pageSize }`. Domain
exceptions map to ProblemDetails in `ApiExceptionHandler` (400, 403, 404, 409, 422, else
500). See [api.md](api.md#conventions).

## Audit trail

`AuditSaveChangesInterceptor` adds one `audit_logs` row per added, modified or deleted
entity inside the same `SaveChanges`, so the audit rows commit or roll back with the
data. `AuditLog` and `Notification` are not audited; concurrency tokens and `UpdatedAt`
are left out of the values; properties whose names look sensitive (password, token,
bank, iban, ssn and similar) are written as `***`. The actor comes from `ICurrentActor`.

## Seeding and background jobs

- `SeedHostedService` runs the idempotent `DemoDataSeeder` at startup only when
  `Seed__Enabled=true` (default false). It never runs implicitly in production.
- `StaleSubmittedTimesheetReminderService` periodically logs timesheets that have been
  Submitted for more than `Jobs__StaleTimesheetDays` days. Off unless
  `Jobs__StaleTimesheetReminder__Enabled=true`. It only logs; it sends no notifications.

## Data conventions

- Keys are `Guid`, generated in code (`Guid.NewGuid()`), not by the database.
- Table and column names are snake_case (`UseSnakeCaseNamingConvention`).
- Enums are stored as strings, max 30 characters.
- Every foreign key uses `ON DELETE RESTRICT`.
- `SaveChanges` stamps `created_at` and `updated_at` in UTC. `created_at` is never
  changed on update.
- Money is `decimal` in C# and `numeric` in the database. Details in
  [database.md](database.md).

## Database

SQL Server is the only supported provider.

- `AddPeopleHubData(connectionString)` calls `UseSqlServer` and points EF at the
  `PeopleHub.Data.Migrations.SqlServer` assembly.
- `PeopleHubDbContext.ApplySqlServerMapping` adds the shadow `row_version` column to every
  `IVersioned` entity and the bracket-quoted filtered unique indexes.
- `DbErrorClassifier` understands SQL Server error numbers.
- In compose, the `api` service depends on the `sqlserver` service.

Whether the suite passes is shown by the CI `test` job, not by this page.

## Configuration

Names only. Values go in `.env` (git-ignored). `.env.example` is the template.

| Name | Used by | Meaning |
| --- | --- | --- |
| `ConnectionStrings__PeopleHub` | API | Database connection string. The API refuses to start without it. |
| `APPLY_MIGRATIONS` | API | `true` applies migrations once at startup. Anything else does nothing. |
| `ASPNETCORE_ENVIRONMENT` | API | Standard ASP.NET Core setting. |
| `Auth__Enabled`, `Auth__JwtKey` | API | Authentication switch and signing key. Credentials live in the `UserAccount` table, created via `POST /api/tenants` and `POST /api/tenants/{id}/users`. |
| `Seed__Enabled` | API | Run the demo data seeder at startup. |
| `Cors__AllowedOrigins__0` | API | Allowed browser origin (compose variable `Cors__AllowedOrigins`). |
| `RateLimiting__Enabled`, `RateLimiting__PermitLimit`, `RateLimiting__WindowSeconds` | API | Per-IP fixed-window limit. |
| `Jobs__StaleTimesheetDays`, `Jobs__StaleTimesheetReminder__Enabled`, `Jobs__StaleTimesheetReminder__IntervalMinutes` | API | Stale timesheet reminder job. |
| `API_BASE_URL` | web | Where Next.js proxies `/api/*`. Build time. |
| `PEOPLEHUB_CONNECTION` | `dotnet ef` design-time factory | Connection string for EF tooling. |
| `PEOPLEHUB_TEST_CONNECTION` | tests | Use this database instead of a container. |
| `MSSQL_*`, `API_PORT`, `WEB_PORT`, `BACKUP_RETENTION_DAYS` | compose and scripts | See `.env.example`. |

## Run it

See the root [README](../README.md) and
[deployment-and-recovery.md](deployment-and-recovery.md#run-everything-locally).
