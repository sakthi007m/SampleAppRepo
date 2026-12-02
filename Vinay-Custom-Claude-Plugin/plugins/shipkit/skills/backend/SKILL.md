---
name: backend
description: Design, build, and debug the server side — API contracts (REST/GraphQL/gRPC), authentication and authorization, validation, caching, background jobs and queues, service boundaries, error handling, idempotency, and observability. Carries the durable method and fetches framework specifics (Node/Express/Nest, .NET, Spring, Django/FastAPI, Go, Rails) via learn. Use for "design this API", "add auth", "this endpoint is slow", "should this be a queue", "how do FE and BE talk here", "we're getting 500s". Detects the installed language, framework, and the repo layout (including sibling UI/backend projects) first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Backend (services, APIs, and the server side)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, root-cause, blast radius, "should we
build this?") and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English, signal confidence). This
skill carries the **durable method** — contracts, auth, resilience, and boundaries. For **framework
and library specifics** (this Nest decorator, that Spring annotation, FastAPI's current dependency
syntax), route to `learn` — never assert them from memory. **Method here; current facts via `learn`.**
Pairs with `database` (the data layer), `infra` (where it runs), and `architecture` (the system shape).
Runtime specifics live in the language skill — `node` (Express/Nest/Fastify), `python`, `dotnet`:
**this skill decides what the API should be; those decide how it behaves on the runtime.** Multi-tenant
concerns (tenant scoping, entitlements, metering) → `saas`.

## Step 0 — Detect the stack AND the repo layout
Per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`, detect before advising. Two things matter here:

**The stack** — language + framework + version:

| Language | Where it lives |
|---|---|
| Node/TS | `package.json` (express, fastify, @nestjs/core, hono, koa) + the lockfile's resolved version |
| .NET | `*.csproj` / `*.sln` — `TargetFramework`, package refs |
| Java/Kotlin | `pom.xml` / `build.gradle` — Spring Boot version |
| Python | `requirements.txt` / `pyproject.toml` — django, fastapi, flask |
| Go | `go.mod` — the Go version + router (chi, gin, echo) |
| Ruby | `Gemfile` — Rails version |

**The layout** — this folder may hold **more than one project**. Before touching anything, establish
whether you're in a single service, a monorepo (`apps/*`, `packages/*`), or **sibling repos** (e.g.
`frontend/` + `backend/`, each with its own `.git`). If a request could touch more than one, **ask
which** (or let the evidence pin it) — don't assume the first one found. See "Working across UI and
backend" below.

## API design — the contract is the product
The API is a **contract other teams build on**. Breaking it is expensive; design it deliberately.

- **Model resources and their state**, not the internals. The URL names a thing; the method names the
  action. Don't leak table names or internal service structure into public paths.
- **Use HTTP honestly** — `200/201/204` for success, `400` malformed, `401` not authenticated, `403`
  authenticated but not allowed, `404` absent (or hidden), `409` conflict, `422` semantically invalid,
  `429` rate-limited, `5xx` **our** fault. Returning `200` with `{"error": ...}` breaks every client,
  proxy, and monitor that reads status codes.
- **Consistent error shape** across every endpoint — a stable machine-readable `code`, a human
  `message`, and a correlation id. Clients switch on the code, humans read the message.
- **Validate at the boundary**, always server-side, with a schema (Zod, class-validator, Pydantic,
  Bean Validation, struct tags). **Client validation is UX, never security** — the client can be
  bypassed entirely.
- **Pagination** on any list that can grow. Prefer **cursor/keyset** over offset for large or
  live-updating sets (offset drifts and gets slow — see `database`).
- **Versioning** — version when you must break. Additive changes (new optional field) don't need it;
  removing or re-typing a field does. Publish the deprecation window before you delete.
- **Idempotency** for anything retried or money-shaped — an `Idempotency-Key` the server records, so a
  retry returns the original result instead of charging twice.
- **Document the contract** — OpenAPI/GraphQL schema generated from the code where possible, so it
  can't drift from reality. This is what the UI team codes against.

**Choosing the style:** REST for resource CRUD and public/simple APIs (cacheable, universally
understood) · **GraphQL** when many clients need different shapes of the same graph (costs: N+1 risk,
caching complexity, query-depth limits needed) · **gRPC** for internal service-to-service where
latency and typed contracts matter (poor browser story without a proxy). Default to REST unless a
named driver says otherwise.

## Authentication & authorization — the two different questions
**Authentication** = who are you. **Authorization** = what may you do. Conflating them is a
recurring source of real breaches.

- **Never roll your own crypto or auth primitives.** Use a vetted library/provider — see
  `integrations` for wiring one in.
- **Passwords** — a slow, salted hash (bcrypt/argon2/scrypt), never a fast hash, never reversible.
- **Sessions vs tokens** — server sessions are trivially revocable; **JWTs are not revocable before
  expiry**, so keep access tokens short-lived and pair with a refresh token you *can* revoke. Choosing
  JWT for "stateless scale" but needing instant logout is the classic mismatch.
- **Validate the token properly** — signature, `exp`, issuer, audience, and the **algorithm** (reject
  `none` and algorithm confusion). Library defaults are not always safe → confirm via `learn`.
- **Authorize on every request, at the server, per resource.** The most common real-world API bug is
  **IDOR/BOLA** — an authenticated user requests `/orders/{someone-elses-id}` and gets it, because the
  code checked "logged in?" but not "yours?". **Scope every query by the owner/tenant**, ideally in
  the data layer so it can't be forgotten (see `database` multi-tenancy).
- **Least privilege** for service accounts, API keys, and DB users too — not just humans.
- **Secrets** come from the environment or a secret manager, **never from source**. Key *names* are
  safe to read and document; values are never read out, logged, or committed (`GIT.md`).
- Regulated domains (audit trails, retention, residency) → `compliance`. Deeper OWASP specifics →
  `learn`, and the `security-reviewer` agent for a change review.

## Reliability — assume everything downstream fails
Every network call, DB query, and third-party API **will** fail. Design for it.

- **Timeouts on every outbound call.** A call with no timeout is an unbounded hang that consumes a
  worker and cascades into an outage. This is the single most-skipped resilience control.
- **Retries only on transient, idempotent operations**, with **exponential backoff + jitter**.
  Retrying a non-idempotent write duplicates it; retrying in lockstep creates a thundering herd.
- **Circuit breaker** on a dependency that's failing — stop hammering it, fail fast, recover on a
  probe. Protects both you and it.
- **Graceful degradation** — a failing recommendations service should hide a panel, not 500 the page.
  Decide per dependency: is it *critical* or *optional*? Say so in code.
- **Never swallow errors.** An empty `catch` that returns a default is a silent failure that hides a
  real outage and turns a loud bug into a mysterious one. Log with context, then handle or re-raise.
- **Backpressure and rate limits** — protect yourself from clients and from your own retries.
- **Health checks** — separate **liveness** (am I running? restart me) from **readiness** (can I serve?
  route traffic away). Conflating them causes restart loops. See `infra`.

## Caching — a correctness decision, not just speed
- **Cache the expensive and the hot**, not everything. Measure first.
- **Know the invalidation story before adding the cache.** TTL (simple, stale for a window) ·
  write-through (fresh, more coupling) · explicit invalidation (precise, easy to get wrong).
  "How does this go stale, and does that matter?" — answer it before caching.
- **Layers:** HTTP/CDN (public, cacheable GETs) → app cache (Redis, shared) → in-process memory (fast,
  per-instance, **inconsistent across instances** — beware).
- **Never cache per-user data in a shared/public cache** — cross-user data leak. Vary correctly.
- **Cache stampede** — when a hot key expires, every request rebuilds it at once. Use a lock or
  staggered TTLs.

## Async work & queues — get it off the request path
Move slow, spiky, or failure-prone work out of the HTTP request: email, image/video processing,
webhooks, reports, third-party sync.

- **Jobs must be idempotent** — at-least-once delivery is the norm, so a job *will* run twice.
- **A dead-letter queue plus a retry policy**, or failed jobs vanish silently.
- **Make jobs small and resumable**; a 40-minute job that fails at minute 39 with no checkpoint is a
  design bug.
- **Ordering is not free** — if you need it, say so explicitly; most queues don't guarantee it by default.
- **Monitor queue depth and job age** — a growing backlog is an early outage signal.
- Scheduled work → a real scheduler with locking, so two instances don't run the same cron twice.

## Service boundaries — resist splitting too early
Per `architecture`: **modular monolith first.** Extract a service only when there's a real seam plus a
scaling or ownership reason. Premature microservices convert simple function calls into network calls
with partial failure, distributed transactions, and a deploy-order problem — for no gain.

When you do split: own your data (no shared database between services), define the contract explicitly,
prefer async events for cross-service side effects, and design for partial failure. Distributed
transactions → sagas with compensating actions, not two-phase commit.

## Observability — you can't fix what you can't see
- **Structured logs** (JSON, key-value) with a **correlation/request id** threaded through every call —
  including into the UI's requests, so one id traces a click to a query.
- **Never log secrets or personal data** — log the event and the id, not the token or the card number.
- **Metrics** — the RED shape (Rate, Errors, Duration) per endpoint, plus saturation (CPU, memory,
  pool, queue depth).
- **Traces** across service and DB boundaries — this is what actually finds "where did the 3 seconds
  go" in a multi-service request.
- **Alert on symptoms users feel** (error rate, latency, queue age), not on every internal metric.

## Working across UI and backend (sibling repos or a monorepo)
A frontend symptom often has a backend root cause. When the folder holds both:

- **Establish the layout first** and name the projects (e.g. *"`web/` React + `api/` .NET"*). If the
  request doesn't pin one, ask which — don't guess.
- **Trace the request end-to-end**: UI call site → network payload/status → route handler → service →
  query. The bug is wherever the data first goes wrong, which is frequently not where it's *displayed*.
- **The contract is the seam.** Most FE/BE bugs are contract drift — a renamed field, a nullable that
  the UI assumes present, a status code the UI doesn't handle, a date/timezone format mismatch, a
  number sent as a string. Check the actual payload against what the UI expects before reading logic.
- **CORS, auth cookies, and base URLs** are the usual "works in Postman, fails in the browser" causes.
- **Change both sides together** when the contract changes, and note the deploy order (backend
  additive-first, then UI) so nothing breaks mid-rollout.
- Backend/DB access while debugging is **read-only by default** — see `debug` and `database`.

## Guardrails
- **Detect language, framework, version, and repo layout first.** Never advise Express patterns to a
  .NET service, or edit the wrong sub-project.
- **Never assert a framework API, limit, or default from memory** → `learn`, cite source + date, mark
  unverified claims `Needs-validation`.
- **Never output a secret value**; key names only (`GIT.md`).
- **Read-only against running systems by default** — writes, migrations, restarts, and production
  access need explicit approval with the exact command shown first.
- **No silent failures.** Flag every swallowed error you find.
- **Right-size** — say so when a queue, a cache, or a second service isn't warranted yet.
- Non-trivial work → an `investigations/` entry (`STYLE.md`); a consequential boundary/contract call →
  an ADR via `architecture`.
