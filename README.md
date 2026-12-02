# SampleAppRepo

## PeopleHub 360

ASP.NET Core (.NET 8) API (`src/PeopleHub.Api`) backed by PostgreSQL 16 (default) or SQL Server 2022 (opt-in) via `src/PeopleHub.Data`.

### Setup

1. `cp .env.example .env` and set a real `POSTGRES_PASSWORD` (`.env` is git-ignored).
2. `docker compose up --build -d`
3. Check health: `curl http://localhost:8080/health`. Compose also starts the web app at http://localhost:3000 (`WEB_PORT`); the API and Swagger are at http://localhost:8080. Auth is off by default, so all endpoints are open; do not expose this publicly.

Migrations are **not** applied at startup. For a deliberate one-off run, set `APPLY_MIGRATIONS=true` in `.env`, start the API, then set it back to `false`.

### Database provider

`DB_PROVIDER` selects the provider (`Postgres` by default, or `SqlServer`). It is passed to the API as `Database__Provider` and read by `scripts/backup.sh` / `scripts/restore.sh`. When unset, everything behaves as Postgres.

```bash
# Postgres (default, unchanged)
docker compose up --build -d

# SQL Server: set DB_PROVIDER=SqlServer and a strong MSSQL_SA_PASSWORD in .env, then
docker compose -f docker-compose.yml -f docker-compose.sqlserver.yml up --build -d
```

The SQL Server override adds a `sqlserver` service (plus a one-shot `sqlserver-init` that fixes volume ownership), points the API at it with `TrustServerCertificate=True` (dev only; use a real certificate in production) and stops the `postgres` service from starting. Keep the `POSTGRES_*` variables in `.env` since the base file still references them. The API image restores all `src/**/*.csproj`, so new projects (e.g. migration assemblies) need no Dockerfile change. SQL Server provider support in the application code is required for the API to run against it.

### Swagger / API explorer

Swagger UI is enabled in every environment (including Production) at `/swagger`; `GET /` redirects there. The OpenAPI document is at `/swagger/v1/swagger.json`. Health endpoints (`/health`, `/health/live`, `/health/ready`) are unchanged.

In GitHub Codespaces, open the Ports tab, set port 8080 visibility to **Public**, then browse to `https://<codespace>-8080.app.github.dev/swagger`.

To try the timesheet flow: create a department and a designation, create two employees, create a project (managed by an employee), assign the first employee to it (`POST /api/projects/{id}/assignments`), then `POST /api/timesheets/draft` (weekStart must be a Monday), `PUT /api/timesheets/{id}/entries`, `submit`, and `approve` using the *other* employee as approver. Errors are RFC 7807 problem details (400 invalid input, 403, 404 not found, 409 state/concurrency conflicts, 412/428 If-Match, 422 rule violations).

### Backup / restore

```bash
chmod +x scripts/*.sh        # once
scripts/backup.sh            # Postgres: backups/peoplehub-<UTC timestamp>.dump
scripts/restore.sh backups/<file>.dump   # prompts, then drops and recreates objects from the dump

# SQL Server (DB_PROVIDER=SqlServer in .env or the environment)
scripts/backup.sh            # backups/peoplehub-<UTC timestamp>.bak
scripts/restore.sh backups/<file>.bak
```

- Postgres uses `pg_dump` / `pg_restore` (custom format, `.dump`).
- SQL Server uses `BACKUP DATABASE ... WITH INIT, COMPRESSION, CHECKSUM` (`.bak`). Restore runs `RESTORE VERIFYONLY`, switches the database to `SINGLE_USER WITH ROLLBACK IMMEDIATE`, restores `WITH REPLACE`, then returns to `MULTI_USER`. The database name comes from `MSSQL_DB` (default `peoplehub`). The SA password is read inside the container and is never put on a command line.
- `restore.sh` rejects the wrong file extension for the provider and asks for confirmation; skip it with `--yes` or `FORCE=1`.

Store backups off-host and test restores regularly.

### Production: WAL archiving / PITR

Logical dumps only recover to the dump time. For production, enable continuous WAL archiving (`wal_level=replica`, `archive_mode=on`, `archive_command` to durable object storage) plus periodic base backups (e.g. `pg_basebackup`, or tools such as pgBackRest/WAL-G), enabling point-in-time recovery with `recovery_target_time`. Prefer a managed PostgreSQL service that provides PITR.

### Authentication & operations

All settings are ASP.NET configuration keys (use `__` in environment variables).

- **Auth** — `Auth:Enabled` (default `false`: everything open, all policies pass). When `true`, every endpoint requires a JWT bearer token except `POST /api/auth/login`, `/health*`, `/` and Swagger. Roles: `Admin`, `HR`, `Manager`, `Employee`; policies: `Authenticated`, `HrOrAdmin`, `ManagerOrAbove`, `AdminOnly`.
- **Signing key** — `Auth:JwtKey` (>= 32 chars, supplied by env/user-secrets, never committed). In Development a missing key generates an ephemeral one (tokens die on restart); outside Development the app refuses to start without it. Also `Auth:Issuer`, `Auth:Audience`, `Auth:TokenLifetimeMinutes`.
- **Login (dev-grade)** — there is no credential store, so users are declared in config: `Auth__DevUsers__0__Email`, `__Password`, `__Role`, optional `__EmployeeId`. Passwords come from env/user-secrets only. Replace with a real identity provider for production.
  ```bash
  curl -s -X POST localhost:8080/api/auth/login -H 'Content-Type: application/json' \
       -d '{"email":"hr@example.com","password":"<password>"}'   # -> {"accessToken": "..."}
  curl -H "Authorization: Bearer <accessToken>" localhost:8080/api/system/info
  ```
  In Swagger click **Authorize** and paste the token. Failures return ProblemDetails (401/403).
- **Rate limiting** — fixed window per client IP: `RateLimiting:Enabled` (true), `PermitLimit` (300), `WindowSeconds` (60); `/health*` is exempt; excess requests get 429 + `Retry-After`.
- **CORS** — `Cors:AllowedOrigins` (array; default none, e.g. `Cors__AllowedOrigins__0=http://localhost:3000`).
- **Request tracing** — `X-Correlation-Id` is accepted (or generated), returned on every response and added to Serilog logs as `CorrelationId`. Security headers (nosniff, frame deny, no-referrer; strict CSP and no-store on `/api`) are added to all responses.
- **System info** — `GET /api/system/info` returns version, provider, environment, start time, uptime (no secrets). Health: `/health`, `/health/live`, `/health/ready`.
- **Background jobs (off by default)** — `Seed:Enabled=true` runs the idempotent demo data seeder at startup. `Jobs:StaleTimesheetReminder:Enabled=true` logs timesheets Submitted for more than `Jobs:StaleTimesheetDays` (3) days every `Jobs:StaleTimesheetReminder:IntervalMinutes` (60). Nothing sends email or push; notification delivery is a logging stub.

## Modules and API surface

The API has 131 paths and 175 operations (Swagger is the source of truth). Besides reference data, timesheets, leave, payroll, assets and audit, it covers: attendance (check-in/out, corrections, holidays), tasks (board, comments, activity, priority), expenses (history, idempotent reimburse), performance (goals, review cycles, reviews), notifications (with preferences), recruitment (openings, candidates, applications, interviews, offers, onboarding, documents) and dashboards. Routes and policies: [docs/api.md](docs/api.md). Not built: [docs/roadmap-and-risks.md](docs/roadmap-and-risks.md).

Lists return `{ items, total, page, pageSize }` (`pageSize` max 100). Employees, assets and tasks send an `ETag`; employee and task updates require `If-Match` (428 if missing, 412 if stale). Domain errors are ProblemDetails (400, 403, 404, 409, 422).

## Tests

About 317 integration tests against a real database, run on both providers (`docs/testing.md`):

```bash
dotnet test PeopleHub.sln
PEOPLEHUB_TEST_PROVIDER=SqlServer dotnet test PeopleHub.sln
DOTNET_ROLL_FORWARD=Major dotnet test PeopleHub.sln   # only newer .NET runtimes installed
```

Docker must be running. API tests run with auth disabled.

## Run locally without Docker

Start a database, then from the repo root:

```bash
export ConnectionStrings__PeopleHub='<connection string>' APPLY_MIGRATIONS=true Seed__Enabled=true
dotnet run --project src/PeopleHub.Api   # DOTNET_ROLL_FORWARD=Major if only .NET 9/10 is installed
```

Set `Database__Provider=SqlServer` for SQL Server. Unset `APPLY_MIGRATIONS` afterwards.

## Frontend

`web/` is a Next.js 15 (App Router, TypeScript, Tailwind CSS) UI for the API: dashboard, login, departments, designations, employees, projects, timesheets, leave, payroll, assets, audit, holidays, attendance, tasks, expenses, performance, notifications and recruitment pages. Pages were built but not all verified in a browser.

```bash
cd web
cp .env.example .env.local   # optional; API_BASE_URL defaults to http://localhost:8080
npm install
npm run dev                  # http://localhost:3000, bound to 0.0.0.0
```

The browser only calls the web origin; Next.js rewrites `/api/*` to `API_BASE_URL`, so no CORS setup is needed and it works in Codespaces with only port 3000 forwarded. Use `npm run build` and `npm run lint` to check changes.