# API

The interactive reference is Swagger UI at `/swagger` (OpenAPI JSON at
`/swagger/v1/swagger.json`). It is enabled in every environment on purpose, and `/`
redirects to it. This page covers conventions and the route map; Swagger is the source of
truth for request and response shapes.

Source: `src/PeopleHub.Api` (`Program.cs`, `Endpoints/`, `Auth/`, `Infrastructure/`).

## Endpoints

The live Swagger document had 131 paths and 175 operations before the multi-tenancy/
configurability work; it has grown since (see the new rows below) and Swagger is the exact
count. "Any user" is the `Authenticated` policy. With `Auth__Enabled=false` every policy passes.

| Area | Routes | Policy |
| --- | --- | --- |
| Tenants, users | `POST /api/tenants` (create a tenant + its first Admin); `POST /api/tenants/{tenantId}/users` | Tenant creation anonymous (there's no tenant to belong to yet); user creation Admin, and only for the caller's own tenant |
| Departments, designations | `/api/departments`, `/api/designations`: POST, GET list; `/{id}`: GET, PUT, DELETE | Reads any user; writes HR or Admin |
| Employees | `/api/employees` POST, GET; `/{id}` GET, PUT; `/{id}/terminate`, `/deactivate`, `/activate` | Reads any user; writes HR or Admin |
| Org chart | `GET /api/org-chart` | Any user with employee read access |
| Projects | `/api/projects` POST, GET; `/{id}` GET, PUT; `/{id}/assignments` POST, GET; `/{id}/assignments/{assignmentId}` DELETE | Reads any user; writes HR or Admin |
| Timesheets | `/api/timesheets/draft`, `/api/timesheets` GET, `/{id}` GET, `/{id}/entries` PUT, `/{id}/entries/{entryId}` DELETE, `/{id}/submit`, `/approve`, `/reject`, `/summary` | Any user; approve and reject Manager or above |
| Tasks | `/api/projects/{projectId}/tasks` POST, GET, `/board`; `/api/tasks` GET, `/mine`, `/overdue`, `/{id}` GET, PUT; `/{id}/assignee` PUT; `/{id}/status` POST; `/{id}/comments` GET, POST; `/{id}/activity` GET | Any user; create, update and assign Manager or above |
| Attendance | `/api/attendance/check-in`, `/check-out`, `/{employeeId}/daily`, `/monthly`, `/history`; `/records/{id}/correction`; `/corrections` POST, GET; `/corrections/{id}` GET, `/approve`, `/reject`; `/report` | Any user; direct correction, correction review and report Manager or above |
| Holidays | `/api/holidays` GET, POST; `/{id}` GET, PUT, DELETE | Reads any user; writes HR or Admin |
| Leave | `/api/leave-types` GET, POST; `/api/leave-requests` POST, GET; `/{id}` GET, `/approve`, `/reject`, `/cancel`; `/api/employees/{employeeId}/leave-balances` | Any user; leave type creation HR or Admin; approve and reject Manager or above |
| Leave policies | `/api/leave-policies` GET, POST; `/{id}` PUT, DELETE | Reads any user; writes HR or Admin. **Not yet read by leave balance calculation** — see `docs/roadmap-and-risks.md` |
| Shifts | `/api/shift-patterns` GET, POST; `/{id}` PUT, DELETE; `/api/shift-assignments` GET, POST | Reads any user; writes HR or Admin. **Not yet read by attendance check-in** |
| Payroll | `/api/payroll/runs` POST, GET; `/{id}`, `/{id}/payslips`; `/api/employees/{employeeId}/salary-structures` GET, POST; `/api/employees/{employeeId}/payslips`; `/api/payslips/{id}` | HR or Admin |
| Assets | `/api/assets` POST, GET; `/{id}` GET, PUT; `/assign`, `/return`, `/assignments` | Reads any user; writes HR or Admin |
| Expenses | `/api/expenses` POST, GET, `/mine`, `/{id}`, `/{id}/history`, `/approve`, `/reject`, `/reimburse`, `/reports/summary`, `/reports/employees/{employeeId}` | Submit, `mine`, read and history any user; full list, review, reimburse and reports Manager or above |
| Performance | `/api/performance/goals` (create, `/team`, `/{id}` GET, PUT, DELETE, `/progress`, `/status`), `/employees/{employeeId}/goals`; `/cycles` GET, POST, `/{id}` GET, PUT, DELETE; `/reviews` POST, `/team`, `/{id}`, `/self-assessment`, `/manager-feedback`, `/finalize`, `/acknowledge`; `/employees/{employeeId}/reviews` | Goals any user (`goals/team` Manager or above); cycle writes HR or Admin; review create, team list, feedback and finalize Manager or above |
| Notifications | `/api/notifications` GET, POST; `/unread-count`; `/{id}/read`; `/read-all`; `/preferences` GET, PUT; `/api/employees/{employeeId}/notification-preferences` GET, PUT | Own notifications and preferences any user; POST and other employees' preferences HR or Admin |
| Recruitment | `/api/recruitment/` `job-openings` (+`open`, `close`), `candidates`, `applications` (+`advance`, `reject`, `withdraw`, `accept-offer`), `interviews` (+`complete`, `cancel`), `offers` (+`extend`, `accept`, `decline`, `expire`, `withdraw`), `onboarding` (`employees/{employeeId}`, `tasks`, `tasks/{id}/complete`, `tasks/{id}/skip`), documents for candidates and employees, `documents/{id}` DELETE | HR or Admin, except job opening reads (any user) and interview reads and complete, onboarding reads and task updates (Manager or above) |
| Dashboards | `/api/dashboard/hr`, `/finance`, `/employee/{employeeId}`, `/manager/{managerId}` | hr and finance HR or Admin; employee any user; manager Manager or above |
| Custom fields | `/api/custom-fields` GET, POST; `/{id}` DELETE; `/api/custom-fields/{entityType}/{entityId}/values` GET, `/{fieldId}` PUT | Reads any user; definitions Admin only; values any user |
| Workflows | `/api/workflows/definitions` GET, POST; `/api/workflows/instances/{id}` GET, `/advance` | Reads any user; defining a workflow Admin only; advancing an instance Manager or above. **Not yet started by any module** — see `docs/roadmap-and-risks.md` |
| Reports | `/api/reports/fields` GET (the field catalog per source module); `/api/reports` GET, POST; `/{id}` GET, DELETE; `/{id}/export` GET (`?format=csv` default or `xlsx`) | Any user |
| Benefits | `/api/benefit-plans` GET, POST; `/{id}` PUT; `/api/dependents` GET, POST; `/{id}` DELETE; `/api/benefit-enrollments` GET, POST; `/{id}/terminate` | Reads and adding dependents any user; plan/enrollment writes HR or Admin |
| Helpdesk | `/api/helpdesk-cases` GET, POST; `/{id}` GET; `/{id}/assign`, `/status`; `/{id}/comments` GET, POST | Create, read and comment any user; assign and status change HR or Admin |
| Surveys | `/api/surveys` GET, POST; `/{id}` GET; `/{id}/open`, `/close`, `/enps`; `/{id}/responses` POST | Reads and submitting a response any user; create/open/close/eNPS HR or Admin |
| Offboarding | `/api/offboarding/employees/{employeeId}` GET; `/tasks/{id}/complete`, `/skip` | HR or Admin (mirrors onboarding's own policy) |
| Webhooks | `/api/webhooks` GET, POST; `/{id}` PUT, DELETE; `/{id}/deliveries` GET | Admin only (subscriptions hold URLs/secrets) |
| Audit | `GET /api/audit-logs` | HR or Admin |
| Auth | `POST /api/auth/login` | Anonymous; 404 while `Auth__Enabled` is false |
| System, health | `GET /api/system/info`; `/health`, `/health/live`, `/health/ready` | Anonymous. Health is never rate limited; `live` runs no checks, `ready` checks the database |

Policies are per route. Beyond a few service checks (task status change needs the assignee
or a manager, performance access, expense approver eligibility), "any user" routes do not
limit a caller to their own data. Some request DTOs still accept an actor or employee id from
the caller; treat that as unproven until verified for the route you rely on.

## Conventions

- **Paging.** List endpoints take `page` (default 1) and `pageSize` (default 25, max 100) and
  return `{ "items": [], "total": 0, "page": 1, "pageSize": 25 }`. Bad values return 400.
- **ETag and If-Match.** Reads of employees, assets and tasks send an `ETag` header and a
  `version` field. Employee PUT, task PUT and task assignee PUT require `If-Match` (428 if
  missing). Employee terminate, activate and deactivate, asset PUT and task status accept it
  optionally. A stale value is 412; `*` matches anything. Performance goals, reviews and
  review cycles take an optional `If-Match` version, but a mismatch there is a 409.
- **Idempotency.** `POST /api/expenses/{id}/reimburse` honours an `Idempotency-Key` header
  (max 100 characters); repeating it returns the original result.

## Authentication

Controlled by `Auth__Enabled` (default `false`). Each tenant seeds four built-in roles
(Admin, HR, Manager, Employee) from a `DefaultRolePermissions` map, but roles are now
dynamic: an Admin can create further custom roles and edit any role's permission grants via
`POST/PUT/DELETE /api/tenants/{tenantId}/roles` (gated on the `admin.roles` permission).
Most routes are authorized against a permission code from the global `Permission` catalog
(`GET /api/permissions`), resolved per request from the caller's `RolePermission` grants
(`IPermissionResolver`, cached ~30s so a grant change takes effect without re-login) — not
the raw JWT role claim. `Authenticated` and `AdminOnly` remain as coarse policies for
routes that aren't about one feature (self-service reads, tenant/user bootstrap).
`GET /api/me` returns the caller's resolved `role`, `roleId` and `permissions` for the web
app to drive its own nav/page gating.

- **Disabled:** every policy passes, so all endpoints are open. The API logs a warning at
  startup. Use this only for local development.
- **Enabled:** JWT bearer tokens, scoped to a tenant. `POST /api/tenants` creates a tenant
  and its first Admin user; `POST /api/auth/login` with `{ "tenantSlug", "email", "password" }`
  returns an access token carrying a `tenant_id` claim; send it as
  `Authorization: Bearer <token>`. Anything not marked anonymous requires a signed-in user.
  Tokens last 60 minutes by default; there is no refresh token and no logout.
- Needs `Auth__JwtKey` (32+ characters, never committed). In Development a missing key
  gives an ephemeral one; elsewhere the API refuses to start.
- **Still dev-grade.** Passwords are hashed (`Microsoft.AspNetCore.Identity.PasswordHasher`),
  but there is still no lockout, password change, refresh token or real identity provider.

## Errors

RFC 7807 problem details (`application/problem+json`), mapped in `ApiExceptionHandler`.
Exception details are never returned.

| Status | Cause |
| --- | --- |
| 400 | Business rule or validation failure, invalid timesheet, malformed body, check-constraint violation |
| 403 | `UnauthorizedAccessException` from services (performance access, expense approver not eligible) |
| 404 | Entity not found |
| 409 | Invalid state transition, inactive employee, self-approval, duplicate payroll run or other unique value, asset already assigned, foreign-key conflict, exhausted concurrency retries, performance version mismatch |
| 412, 428 | Stale or missing `If-Match` |
| 422 | Daily hours over 24, missing project assignment, insufficient leave balance |
| 429 | Rate limit exceeded (with `Retry-After`) |
| 500 | Anything unclassified |

## Cross-cutting behaviour

| Concern | Behaviour | Setting |
| --- | --- | --- |
| Correlation id | `X-Correlation-Id` is accepted (short, log-safe values only) or generated, echoed on the response and added to log entries. | none |
| Security headers | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Cross-Origin-Resource-Policy` on all responses. A strict CSP and `Cache-Control: no-store` on `/api/*` only (Swagger UI needs inline scripts). | none |
| Rate limiting | Fixed window per client IP, 300 requests per 60 seconds by default. Over the limit: 429 with `Retry-After` and a problem body. | `RateLimiting__Enabled`, `__PermitLimit`, `__WindowSeconds` |
| CORS | Off unless origins are configured. | `Cors__AllowedOrigins__0` (compose maps `Cors__AllowedOrigins` onto it) |
| Audit | Every insert, update and delete through EF writes an `audit_logs` row in the same transaction. See [architecture.md](architecture.md#audit-trail). | none |

Behind the Next.js server the API sees one client IP, so all web users share one rate limit
bucket. Raise `RateLimiting__PermitLimit` or forward the client IP before putting real
traffic through the web app.

## Try it

```bash
curl -i http://localhost:8080/health
curl -s http://localhost:8080/api/system/info
curl -s 'http://localhost:8080/api/employees?page=1&pageSize=5'
```

In a Codespace, make port 8080 public and open `<forwarded-url>/swagger`.
