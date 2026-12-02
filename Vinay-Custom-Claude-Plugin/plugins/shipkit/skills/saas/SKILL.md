---
name: saas
description: Build and operate a multi-tenant SaaS or white-label product — tenant isolation at the data layer (RLS, ORM scopes), tenant context propagation, onboarding and provisioning, plans and entitlements, usage metering and billing correctness, per-tenant config, theming and custom domains, noisy-neighbour limits, tenant-aware logging, data export and deletion. Use for "make this multi-tenant", "add billing", "white-label this", "gate this by plan", "a tenant sees another tenant's data", "meter usage", "onboard a customer". Detects the existing tenancy model first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# SaaS & white-label (multi-tenant products)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. This skill carries
the **durable method** — isolation, entitlements, metering, per-tenant config. For **vendor specifics**
(Stripe's current API, an auth provider's org model, a cloud service's limits), route to `learn` —
never assert them from memory. **Method here; current facts via `learn`.**

Pairs with `architecture` (choosing the tenancy model in the first place), `database` (where isolation
is enforced), `backend` (tenant context through the request path), `compliance` (regulated tenants),
and `enterprise` (what large customers demand before signing).

## The one rule everything else serves
**A tenant must never see another tenant's data.** Every other concern here is secondary. A cross-tenant
leak is not a bug — it is a breach, reportable, and the fastest way to lose a customer base. Design so
that leaking requires *deliberate* effort, not so that safety requires *remembering*.

## Step 0 — Detect the existing model before changing anything
| What | Where to look |
|---|---|
| Tenancy model | schema: a `tenant_id`/`org_id` column, separate schemas, or separate DBs |
| Tenant resolution | subdomain, custom domain, JWT claim, header, or path segment |
| Enforcement point | ORM global scope / RLS policy / middleware / hand-written `where` clauses |
| Plans & limits | a `plans`/`subscriptions` table, a flags service, or hardcoded checks |
| Billing | Stripe or similar — and whether usage is metered anywhere |

**Retrofitting tenancy onto a single-tenant app is a migration, not a feature.** Say so plainly if
that's the situation, and scope it: schema change → backfill → enforcement → verification.

## Tenant isolation — enforce in ONE place, not in every query
The isolation spectrum (see `architecture` for choosing): shared DB + `tenant_id` · schema-per-tenant ·
DB-per-tenant. Most products should start at shared-DB and move only when isolation needs demand it.

**Whatever the model, the failure is the same: a query that forgot the tenant filter.** Hand-written
`where tenant_id = ?` on every query *will* eventually be forgotten — by a new hire, in a hotfix, at
2am. Push enforcement below the code that developers write:

- **Postgres Row-Level Security** — the database refuses to return other tenants' rows even if the
  query omits the filter. The strongest option; the app sets the tenant per connection/transaction.
- **ORM global scope / query filter** — applied automatically to every query on tenant-owned models
  (Prisma extensions, EF Core global query filters, Django managers, Sequelize scopes).
- **A repository layer** that takes tenant context in its constructor, so no call site can skip it.

Then **test the enforcement, not just the feature**: a test that asserts tenant A's request cannot read
tenant B's row is worth more than a hundred feature tests. Add it when you add isolation.

**Traps that defeat isolation even when the main path is right:**
- **Background jobs and cron** run with no request context — the tenant must be carried *in the job
  payload* and re-established in the worker. This is the most common leak path.
- **Admin/internal endpoints and support tooling** that intentionally bypass scoping — the second most
  common. Gate them separately and log every access.
- **Caches keyed without the tenant** — one tenant's response served to another. Every cache key
  includes the tenant id, always.
- **Aggregates, reports, exports, and search indexes** — often written outside the ORM, in raw SQL,
  where the global scope doesn't apply.
- **File/blob storage paths** — a predictable path with no tenant check is an IDOR waiting to happen.
- **A shared connection pool with RLS** — the tenant setting must be reset per checkout, or a
  connection carries the previous tenant's context.

## Tenant context — resolve once, carry everywhere
- **Resolve at the edge** (subdomain, custom domain, or token claim), validate it against the
  authenticated user's memberships, then attach it to the request context.
- **Never take the tenant id from a client-supplied body or query param** without checking membership —
  that's a one-line privilege escalation.
- **A user may belong to several tenants.** Decide early whether that's supported; retrofitting it
  touches auth, session, and every unique constraint. Login then answers *two* questions: who are you,
  and which tenant are you acting in.
- Propagate the tenant into **logs, traces, metrics, and job payloads** — see observability below.

## Plans & entitlements — one source of truth
- **Gate on an entitlement, not a plan name.** `if (plan === "pro")` scatters plan logic everywhere and
  breaks on the first custom enterprise deal. `if (can(tenant, "export_csv"))` survives new plans,
  trials, add-ons, and one-off contracts.
- **Enforce on the server.** Hiding a button is UX, not a limit — the API must refuse.
- **Decide the over-limit behaviour deliberately**: block, allow-and-bill, or soft-warn. Each is
  defensible; an accidental one is not. Say what happens at the boundary.
- **Grandfathering is inevitable** — existing tenants keep old terms when plans change. Model plan
  *assignment* per tenant rather than deriving limits from a global config.

## Usage metering & billing — correctness beats cleverness
Billing bugs cost trust disproportionately: undercharge and you lose revenue silently; overcharge and
you lose the customer loudly.

- **Record raw usage events, then aggregate.** Never increment a running total as the only record —
  it can't be audited, corrected, or recomputed after a bug.
- **Metering must be idempotent.** A retried request must not double-count; give each event a stable id.
- **Reconcile** what you metered against what you invoiced, on a schedule (`compliance` covers the
  method). Silent divergence is the norm without it.
- **Let the billing provider own money.** Don't reimplement proration, tax, dunning, or invoices —
  fetch the provider's current behaviour via `learn` and integrate (`integrations`).
- **Webhooks are the source of truth for subscription state**, and they arrive out of order, more than
  once, and sometimes late. Handle idempotently; never assume the checkout redirect means paid.
- **Test the lifecycle**, not just signup: upgrade, downgrade, cancel mid-cycle, payment failure, dunning,
  reactivation. Downgrade is where entitlement bugs surface — data may now exceed the smaller plan's limits.

## Onboarding & provisioning
- **Signup must be idempotent and atomic** — a half-created tenant (billing set up, schema missing) is
  a support ticket. Make it retry-safe.
- **Seed the minimum a tenant needs to be usable** — default roles, settings, sample data if it helps.
  An empty product on first login is the top churn point.
- **Provisioning that can't be instant should be explicit** (a "setting up" state), not a spinner that
  hides a failure.
- **Offboarding is part of this.** Export and deletion must exist before a customer asks — often a
  contractual requirement (`compliance`). Deletion must actually delete, including backups policy,
  caches, search indexes, and blob storage.

## White-label — configuration, never a fork
**Forking the codebase per client is the trap that kills white-label products.** Two clients become
two codebases; ten become unmaintainable. Every branded difference is *data*, not code.

- **Theming via design tokens** (colors, logo, fonts, radius) resolved per tenant at runtime, not
  compile time — see `ui-ux` for the token system.
- **Custom domains** need wildcard or per-tenant TLS, a domain→tenant mapping, and a verification step
  (`infra` for the certificate and routing mechanics).
- **Per-tenant feature config** flows through the same entitlement system as plans — one mechanism.
- **Content and copy** (terms, emails, support links) are tenant config too; hardcoded product names
  are the first thing to leak into a white-label instance.
- **Email deliverability** — sending as the tenant's domain needs SPF/DKIM setup per domain. Frequently
  forgotten until mail lands in spam.
- **Draw the line explicitly**: what varies per tenant vs what is universal. Without that line, every
  client request becomes a special case in code.

## Noisy neighbours — one tenant must not degrade the rest
- **Rate limit per tenant, not just globally** — a global limit lets one tenant consume everyone's quota.
- **Bound expensive operations per tenant** — report generation, exports, bulk imports. Queue them with
  per-tenant concurrency (`backend`).
- **Watch for the outlier tenant** — the one with 100× the data. Queries fine at p50 tenant size can
  time out for them, and pagination assumptions break.
- **Separate the largest tenants** when density stops paying — a dedicated DB or instance for the top
  few is a normal, healthy step up the ladder (`architecture`).

## Tenant-aware operations
- **Every log line, trace, and metric carries the tenant id** — otherwise "is this broken for everyone
  or one customer?" is unanswerable, and that is the first question in every incident.
- **Per-tenant dashboards** for error rate and latency; an outage for one tenant is invisible in a
  global average.
- **Support impersonation** ("view as tenant") is the highest-risk feature you will build: require
  explicit authorization, log every use immutably, time-box the session, and make it visibly distinct
  in the UI. Enterprise buyers and auditors ask about it specifically (`enterprise`, `compliance`).
- **Migrations run across all tenants** — schema-per-tenant means N migrations, with partial-failure
  states. Plan for resumability (`database`).

## Guardrails
- **Detect the existing tenancy model first**; never assume shared-DB. Changing the model is a
  migration with a data-integrity risk, not a refactor.
- **Isolation is enforced below developer code** (RLS / global scope / repository), and it is **tested**
  with an explicit cross-tenant denial test.
- **A suspected cross-tenant leak is an incident** — mitigate first, investigate second
  (`ENGINEERING.md`), and treat disclosure as a compliance question (`compliance`).
- **Never assert a billing or auth provider's current API from memory** → `learn`, cite source + date.
- **Never output a secret value or real tenant data**; key names and anonymized examples only (`GIT.md`).
- Record tenancy, billing, and isolation decisions as an ADR (`architecture`) — these are expensive to
  reverse and future engineers must know why.
