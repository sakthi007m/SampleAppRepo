# Testing

All tests live in `tests/PeopleHub.IntegrationTests` (xUnit, FluentAssertions,
Testcontainers, Respawn). There are about **317 tests** (`dotnet test --list-tests`), and
the same suite runs on both providers. There are no separate unit-test projects, and the
`web/` app has lint and build checks only (no test runner).

## Approach

The tests talk to a **real database**, not an in-memory fake, because the rules being tested
live in the database (unique and partial indexes, check constraints, foreign keys,
concurrency tokens, decimal precision, serializable transactions).

The provider comes from `PEOPLEHUB_TEST_PROVIDER` (`Postgres` default, or `SqlServer`).
`DatabaseFixture`:

1. If `PEOPLEHUB_TEST_CONNECTION` is set, use that database. Otherwise start a disposable
   `postgres:16` or `mssql/server:2022-latest` container with Testcontainers.
2. Apply the EF Core migrations once, using the provider's migrations assembly.
3. Before every test, Respawn deletes all rows except `__EFMigrationsHistory`.

API tests (`ApiTestBase`) host the real API with `WebApplicationFactory` on a loopback
Kestrel port, **with auth disabled**, against the same database.

## What is covered

| Files | Covers |
| --- | --- |
| `SchemaAndConstraintTests`, `ProviderTests` | Migrations apply and match the model; constraints and foreign keys; both providers have the same tables and columns; SQL Server row version and filtered indexes. |
| `ServiceTests`, `TierOneDefectTests`, `StreamATests` | Leave, payroll and asset services, races and concurrency fixes. |
| `TimesheetTests`, `TimesheetQaTests` | Timesheet lifecycle and rules. |
| `StreamDAuditAndSeedTests` | Audit rows, redaction, seeder idempotency. |
| `Api*Tests` | HTTP behaviour of employees, reference data, leave, payroll and assets: status codes, paging, ETag and If-Match, problem details. |
| `ModAttendance*`, `ModTasks`, `ModExpenses*`, `ModPerformance*`, `ModNotifications*`, `ModRecruitment`, `ModDashboards` | The module services (attendance with corrections and holidays, tasks, expenses with idempotency, performance with cycles, notifications with preferences, recruitment, dashboards) and their schema. |

CI also runs, outside `dotnet test`: the migration drift check per provider, the web lint
and build, a Docker build of both images and `docker compose config` for both profiles. See
[deployment-and-recovery.md](deployment-and-recovery.md#continuous-integration).

## Run the tests

You need Docker running (or a database in `PEOPLEHUB_TEST_CONNECTION`).

```bash
dotnet test PeopleHub.sln                                   # PostgreSQL
PEOPLEHUB_TEST_PROVIDER=SqlServer dotnet test PeopleHub.sln # SQL Server
```

Success looks like `Passed!  - Failed: 0, ...`. The first run is slower because Docker
pulls the database image.

### Only newer .NET runtimes installed

The projects target `net8.0`. With only .NET 9 or 10 runtimes, `dotnet test` stops with
"You must install or update .NET to run this application". Let the host roll forward:

```bash
DOTNET_ROLL_FORWARD=Major dotnet test tests/PeopleHub.IntegrationTests
DOTNET_ROLL_FORWARD=Major PEOPLEHUB_TEST_PROVIDER=SqlServer dotnet test tests/PeopleHub.IntegrationTests
```

CI installs .NET 8, so it does not need the variable. This is also why the API test host
uses real Kestrel instead of the in-memory `TestServer`.

### Use your own database

Use a database that is only for tests: Respawn deletes all rows before each test.

```bash
export PEOPLEHUB_TEST_CONNECTION='<connection string>'
dotnet test PeopleHub.sln
```

The user needs rights to create tables. `Migrations_ApplyFromScratchOnEmptyDatabase` also
needs `CREATE DATABASE`; it creates and drops `ph_scratch_<random>`.

### Run one test

```bash
dotnet test tests/PeopleHub.IntegrationTests --filter "FullyQualifiedName~ParallelApprovals_NeverOverdraw"
```

## If it fails

| Message | Cause and fix |
| --- | --- |
| `You must install or update .NET to run this application` | Use `DOTNET_ROLL_FORWARD=Major`, or install the .NET 8 runtime. |
| Docker or Testcontainers cannot connect | Docker is not running. Start it, or set `PEOPLEHUB_TEST_CONNECTION`. |
| `No tables found. Ensure your target database has at least one non-ignored table to reset.` | Migrations were not applied to the database the tests use. Check the fixture uses `DependencyInjection.ConfigurePeopleHubOptions`. |

## Not covered

- **Auth.** API tests run with auth disabled, so JWT login, role policies and 401/403
  behaviour on real routes are not tested. Verify through Swagger or `curl` with
  `Auth__Enabled=true`.
- **Rate limiting and CORS** have no tests.
- Most module endpoints are covered through their services, not over HTTP.
- The web app: lint and build only. No mobile app exists, so no mobile tests.
- Data-cleanup migrations on populated data (see
  [roadmap-and-risks.md](roadmap-and-risks.md#known-risks)).

The CI `test` job runs the suite once per provider (matrix `Postgres`, `SqlServer`), then
fails if `dotnet list package --vulnerable` reports anything. A green `test (SqlServer)` run
is the evidence for SQL Server.

## Check the web app

```bash
cd web
npm ci
npm run lint
npm run build
```
