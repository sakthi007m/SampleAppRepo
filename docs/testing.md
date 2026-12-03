# Testing

All tests live in `tests/PeopleHub.IntegrationTests` (xUnit, FluentAssertions,
Testcontainers, Respawn). There are about **317 tests** (`dotnet test --list-tests`) against
SQL Server. There are no separate unit-test projects, and the `web/` app has lint and build
checks only (no test runner).

## Approach

The tests talk to a **real database**, not an in-memory fake, because the rules being tested
live in the database (unique and filtered indexes, check constraints, foreign keys,
concurrency tokens, decimal precision, serializable transactions).

`DatabaseFixture`:

1. If `PEOPLEHUB_TEST_CONNECTION` is set, use that database. Otherwise start a disposable
   `mssql/server:2022-latest` container with Testcontainers.
2. Apply the EF Core migrations once.
3. Before every test, Respawn deletes all rows except `__EFMigrationsHistory`.

API tests (`ApiTestBase`) host the real API with `WebApplicationFactory` on a loopback
Kestrel port, **with auth disabled**, against the same database.

## What is covered

| Files | Covers |
| --- | --- |
| `SchemaAndConstraintTests`, `ProviderTests` | Migrations apply and match the model; constraints and foreign keys; row version concurrency tokens and filtered indexes. |
| `ServiceTests`, `TierOneDefectTests`, `StreamATests` | Leave, payroll and asset services, races and concurrency fixes. |
| `TimesheetTests`, `TimesheetQaTests` | Timesheet lifecycle and rules. |
| `StreamDAuditAndSeedTests` | Audit rows, redaction, seeder idempotency. |
| `Api*Tests` | HTTP behaviour of employees, reference data, leave, payroll and assets: status codes, paging, ETag and If-Match, problem details. |
| `ModAttendance*`, `ModTasks`, `ModExpenses*`, `ModPerformance*`, `ModNotifications*`, `ModRecruitment`, `ModDashboards` | The module services (attendance with corrections and holidays, tasks, expenses with idempotency, performance with cycles, notifications with preferences, recruitment, dashboards) and their schema. |
| `TenantIsolationTests` | The global tenant query filter actually isolates two tenants (the one bug that can't ship), per-tenant unique indexes don't collide across tenants, and `IIdentityService` tenant/user creation + login. |
| `TenantEndpointTests` | HTTP-level `POST /api/tenants` smoke test (works regardless of `Auth:Enabled`, since it's anonymous). |
| `ConfigurabilityTests` | `IWorkflowEngine` (multi-step advancement, rejection, amount-threshold step skipping, no-definition-configured), `ICustomFieldService` (define/set/get round-trip, data-type validation, duplicate names), `ILeavePolicyService` (designation-specific overriding the default, duplicate detection), `IShiftService` (assignment resolution by date). |
| `ReportingTests` | `IReportingService`: field catalog, rejecting an unknown field, CSV export row count/values matching the database (with a filter applied), Excel export columns/rows, duplicate report names. |
| `Phase4ModulesTests` | Benefits (enroll/terminate, duplicate plan name), Helpdesk (create/assign/comment/resolve), Surveys (submit response, eNPS math, duplicate response, response-to-unopened-survey), Offboarding (auto-created checklist, task completion), Webhooks (a real local `HttpListener` receives a signed payload end to end through `WebhookDeliveryBackgroundService`; an unmatched event type delivers nothing). |

CI also runs, outside `dotnet test`: the migration drift check, the web lint and build, a
Docker build of both images and `docker compose config`. See
[deployment-and-recovery.md](deployment-and-recovery.md#continuous-integration).

## Run the tests

You need Docker running (or a database in `PEOPLEHUB_TEST_CONNECTION`).

```bash
dotnet test PeopleHub.sln
```

Success looks like `Passed!  - Failed: 0, ...`. The first run is slower because Docker
pulls the database image.

### Only newer .NET runtimes installed

The projects target `net8.0`. With only .NET 9 or 10 runtimes, `dotnet test` stops with
"You must install or update .NET to run this application". Let the host roll forward:

```bash
DOTNET_ROLL_FORWARD=Major dotnet test tests/PeopleHub.IntegrationTests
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

The CI `test` job runs the suite once against SQL Server, then fails if
`dotnet list package --vulnerable` reports anything.

## Check the web app

```bash
cd web
npm ci
npm run lint
npm run build
```
