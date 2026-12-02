# Architecture

This page describes what is in the repo. For what is missing, see
[roadmap-and-risks.md](roadmap-and-risks.md).

PeopleHub 360 is an ASP.NET Core (.NET 8) API on one relational database (PostgreSQL
or SQL Server), plus a Next.js web app in `web/` that proxies to the API.
There is no mobile app.

## Projects

Listed in `PeopleHub.sln` (except `web/`, which is a Node project).

| Project | Path | What it holds |
| --- | --- | --- |
| `PeopleHub.Api` | `src/PeopleHub.Api` | Host: Serilog, auth, rate limiting, CORS, Swagger, health checks, minimal-API endpoints, hosted services (seeding, a reminder job), the optional migration step. |
| `PeopleHub.Data` | `src/PeopleHub.Data` | EF Core `PeopleHubDbContext`, entities, table configuration, provider switch, the audit interceptor, the demo data seeder, the core business services (leave, payroll, assets, timesheets) and the feature modules under `Modules/`. |
| `PeopleHub.Data.Migrations.Postgres` | `src/PeopleHub.Data.Migrations.Postgres` | EF Core migrations for PostgreSQL and the `dotnet ef` design-time factory. |
| `PeopleHub.Data.Migrations.SqlServer` | `src/PeopleHub.Data.Migrations.SqlServer` | EF Core migrations for SQL Server and its design-time factory. |
| `PeopleHub.IntegrationTests` | `tests/PeopleHub.IntegrationTests` | xUnit tests against a real database. See [testing.md](testing.md). |
| `web` | `web` | Next.js (App Router, TypeScript, Tailwind) frontend. |

Each migrations project references `PeopleHub.Data`. `PeopleHub.Api` and the tests
reference `PeopleHub.Data` and both migrations projects. Each provider has its own
migrations project because the generated SQL differs per provider. A model change
needs a migration in both; CI's `migration drift` job fails if either is missing.

Inside `PeopleHub.Data`:

| Folder | Purpose |
| --- | --- |
| `Entities/` | Plain classes and enums. No navigation properties. |
| `Configurations/` | One `IEntityTypeConfiguration` per table. |
| `Providers/` | Provider enum, error classifier, concurrency-token helper, model cache key. |
| `Interceptors/` | `AuditSaveChangesInterceptor` and `ICurrentActor`. |
| `Seed/` | `DemoDataSeeder`. |
| `Services/` | Leave, payroll, asset and timesheet services, `TransactionRunner`, domain exceptions, paging helper. |
| `Modules/` | One folder per feature module, each with services, models and a `...Module.cs` DI registration: `Attendance` (check-in, corrections, holidays), `Tasks` (comments, activity, priority), `Expenses` (history, idempotency keys), `Performance` (goals, cycles, reviews), `Notifications` (preferences, a logging-only channel), `Recruitment` (openings, candidates, applications, interviews, offers, onboarding, documents), `Dashboards`. |

Endpoints live in `PeopleHub.Api/Endpoints` (core areas) and `Endpoints/Modules` (the module
areas). The API exposes 131 paths and 175 operations. Both providers have five migrations,
the latest being `ModulesSchemaExtension`, which added 12 tables.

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
- In compose, `api-postgres` and `api-sqlserver` both have the network alias `api`;
  `web` targets `http://api:8080`. Only one provider profile runs at a time.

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

## Authentication and authorization

`Auth__Enabled` (default false) switches JWT bearer authentication on. When off, every
policy passes and endpoints are open; when on, a fallback policy requires a signed-in
user and endpoints apply `Authenticated`, `ManagerOrAbove`, `HrOrAdmin` or `AdminOnly`.
Credentials come from a configuration-based dev user list; there is no user table, RBAC
table or identity provider. Details in [api.md](api.md#authentication).

## Concurrency and errors

Many entities (employees, assets, tasks, goals, reviews, review cycles, leave, payroll,
timesheets, expenses) implement `IVersioned` (PostgreSQL `xmin`, SQL Server `row_version`).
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

## Provider switch

`DatabaseProvider` has two values: `Postgres` (default) and `SqlServer`. Select it with
`Database__Provider`.

- `PeopleHubDatabaseOptions` parses the provider name, case-insensitive. Empty means
  Postgres. An unknown value throws at startup.
- `AddPeopleHubData(provider, connectionString)` calls `UseNpgsql` or `UseSqlServer`
  and points EF at that provider's migrations assembly. `ProviderModelCacheKeyFactory`
  keeps one cached model per provider.
- `Program.cs` reads `Database:Provider` and registers the matching health check
  (`AddNpgSql` or `AddSqlServer`).
- For SQL Server, `PeopleHubDbContext.ApplyProviderMapping` swaps Postgres `xmin` for a
  `row_version` column, `jsonb` for `nvarchar(max)`, and rewrites the filtered unique
  indexes with bracket quoting.
- `DbErrorClassifier` understands PostgreSQL SQLSTATEs and SQL Server error numbers.
- The test fixture and CI matrix select the provider with `PEOPLEHUB_TEST_PROVIDER`
  (see [testing.md](testing.md)).
- In compose, the profiles `postgres` and `sqlserver` choose the database and the matching
  api service.

Whether the SQL Server path passes the full suite is shown by the CI `test (SqlServer)`
job, not by this page.

## Configuration

Names only. Values go in `.env` (git-ignored). `.env.example` is the template.

| Name | Used by | Meaning |
| --- | --- | --- |
| `ConnectionStrings__PeopleHub` | API | Database connection string. The API refuses to start without it. |
| `Database__Provider` | API | `Postgres` or `SqlServer`. |
| `APPLY_MIGRATIONS` | API | `true` applies migrations once at startup. Anything else does nothing. |
| `ASPNETCORE_ENVIRONMENT` | API | Standard ASP.NET Core setting. |
| `Auth__Enabled`, `Auth__JwtKey`, `Auth__DevUsers__N__*` | API | Authentication switch, signing key, dev credential store. |
| `Seed__Enabled` | API | Run the demo data seeder at startup. |
| `Cors__AllowedOrigins__0` | API | Allowed browser origin (compose variable `Cors__AllowedOrigins`). |
| `RateLimiting__Enabled`, `RateLimiting__PermitLimit`, `RateLimiting__WindowSeconds` | API | Per-IP fixed-window limit. |
| `Jobs__StaleTimesheetDays`, `Jobs__StaleTimesheetReminder__Enabled`, `Jobs__StaleTimesheetReminder__IntervalMinutes` | API | Stale timesheet reminder job. |
| `API_BASE_URL` | web | Where Next.js proxies `/api/*`. Build time. |
| `PEOPLEHUB_CONNECTION` | `dotnet ef` design-time factory | Connection string for EF tooling. |
| `PEOPLEHUB_TEST_CONNECTION`, `PEOPLEHUB_TEST_PROVIDER` | tests | Use this database instead of a container; choose the provider. |
| `COMPOSE_PROFILES`, `POSTGRES_*`, `MSSQL_*`, `API_PORT`, `WEB_PORT`, `DB_PROVIDER`, `BACKUP_RETENTION_DAYS` | compose and scripts | See `.env.example`. |

## Run it

See the root [README](../README.md) and
[deployment-and-recovery.md](deployment-and-recovery.md#run-everything-locally).
