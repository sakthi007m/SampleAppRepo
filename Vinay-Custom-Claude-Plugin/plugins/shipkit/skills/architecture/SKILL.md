---
name: architecture
description: System & product architecture — design and pressure-test how a system should be built, right-sized to its stage (startup MVP → mid-market → enterprise/regulated) and delivery model (SaaS multi-tenant, white-label, PaaS/IaaS). Carries the durable method (scaling ladder, capacity math, tenancy models, tradeoff frameworks) and fetches live facts via learn. Use for "design a system like WhatsApp/Uber/Amazon/Shopify/UPI/ONDC", "how do we scale this", "multi-tenant vs single-tenant", "build vs buy", "should this be microservices". Always ends in an ADR.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Architecture (design & pressure-test a system)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, blast radius, tradeoffs, "should we
build this?") and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English, signal confidence). This
skill carries the **durable method** of system design — the questions, ladders, and models that don't
go stale. For **live specifics** (a payment-rail spec, a cloud service's current limits, how a named
product actually scales today), route to `learn` — never assert them from memory. **Method here;
current facts via `learn`.** Pairs with `perspectives` (architect/CFO lens) for the business angle.

## The cardinal rule — right-size to the stage
The most expensive architecture mistake is **over-engineering for scale you don't have**. A 200-user
MVP built like Uber burns runway on complexity that earns nothing. Equally, a mid-market app on a
single unindexed Postgres falls over at growth. **Match the design to the real stage and load** —
and say plainly when the user is over- or under-building.

Ask (or infer) two things before designing: **What stage?** and **What's the real load** (users,
QPS, data size, growth)? If unknown, make a back-of-envelope estimate and state it as an assumption.

| Stage | Default posture | Typical shape |
|---|---|---|
| **Startup / MVP** | Ship fast, cheap, reversible. **Monolith-first.** Managed services over self-hosted. Defer scale, defer microservices. Optimize for learning speed, not throughput. | One deployable app + one managed DB (Postgres) + a managed host (Vercel/Render/Fly) + a queue only if truly needed. |
| **Mid-market / scale-up** | Now load is real. Climb the **scaling ladder** deliberately, measure first. Extract a service only when a clear seam + scaling/ownership reason exists. Cost-aware. | Modular monolith or a few services + cache + read replicas + a real queue + observability. |
| **Enterprise / regulated** | Compliance, audit, data residency, SLAs, SSO/RBAC drive the design as much as load. Boring & proven. | Clear service boundaries, IaC, DR/backups, audit logging, compliance controls (fetch the specific standard via `learn`). |

> **YAGNI is a first-class tool.** Recommending "don't build that yet — a monolith is correct here"
> is senior work, not a cop-out. Name the trigger that *would* justify the complex option later.

## The scaling ladder — climb it in order, only as load demands
Don't jump to sharding when a cache would do. Each rung buys headroom; take the next only when
measurement shows the current one is the bottleneck.

1. **Measure** — find the actual bottleneck (slow query? CPU? I/O? N+1?). Don't optimize blind.
2. **Vertical** — bigger box. Cheapest first step; buys time.
3. **Cache** — CDN for static/edge; app cache (Redis) for hot reads. Biggest early win for read-heavy.
4. **DB read scaling** — indexes first (often the real fix), then read replicas for read-heavy loads.
5. **Async** — move slow/spiky work off the request path to a **queue** (email, image processing, webhooks).
6. **Horizontal app tier** — stateless app behind a load balancer; scale out N instances.
7. **DB write scaling** — partition / **shard** (last resort — high complexity), or a store fit for the shape (time-series, search, KV).
8. **Decompose** — split the monolith along real seams (CQRS, event-driven) when teams/scaling need independence.

State which rung the system is on and which is next — not the whole ladder every time.

## Back-of-envelope capacity (do the math, don't guess)
Before choosing infra, estimate: **QPS** (DAU × actions/day ÷ 86 400; peak ≈ 2–10× average),
**storage** (rows/day × size × retention), **bandwidth** (payload × QPS), **read:write ratio** (drives
cache/replica strategy). One order-of-magnitude estimate changes the design — say the numbers.

## Delivery / tenancy models
Pick the model *first* — it shapes data, auth, and deploy. Fetch a provider's current specifics via `learn`.

**This section chooses the model; `saas` builds it** (isolation enforcement, tenant context, metering,
entitlements, white-label config). Route there once the model is decided. Large-buyer requirements
(SSO, SCIM, audit, residency) → `enterprise`.

- **SaaS multi-tenancy** — one codebase, many customers. Isolation spectrum:
  - *Shared DB, tenant-id column* — cheapest, densest; risk = a missing `tenant_id` filter leaks data (enforce at the data layer, not per-query).
  - *Schema-per-tenant* — middle ground; more isolation, more migration overhead.
  - *DB-per-tenant* — strongest isolation (regulated/enterprise), highest ops cost.
  Choose by isolation need × tenant count × compliance. Most startups: shared DB + rigorous tenant scoping.
- **White-label** — one product, many branded instances. Needs: per-tenant **theming** (tokens/config, not forks), **custom domains** (wildcard TLS + routing), per-tenant feature flags & config, tenant-aware assets. Keep it **config-driven, never code-forked per client** — forking per client is the trap that kills white-label maintainability.
- **Cloud responsibility (SaaS / PaaS / IaaS)** — know where *your* responsibility starts:
  - *IaaS* (EC2/VMs) — you own OS→app→scaling. Max control, max ops.
  - *PaaS* (App Engine/Render/Vercel/Fly) — you own the app; platform owns runtime/scaling. Best default for startups/mid-market.
  - *SaaS/serverless/managed* (Lambda, managed DB, Auth0, Stripe) — you own config+integration. Least ops; **buy over build** for undifferentiated pieces (auth, payments, email, search).
  - Guidance: **buy the undifferentiated, build the differentiator.** Fetch current pricing/limits via `learn`.
- **Marketplace / platform / multi-sided** (Uber, Amazon, ONDC) — model each side (supply/demand), the matching/discovery core, and the transaction/settlement rail as distinct concerns.

## Reference architectures (name the pattern; fetch current detail via learn)
When the user cites a well-known system, don't recite a stale diagram — identify the **core hard
problem** and the **pattern that solves it**, then route to `learn` for the current, specific design.

| "Like…" | Core problem | Pattern to reach for |
|---|---|---|
| WhatsApp / Messenger | Real-time delivery, presence, ordering, offline | Persistent connections (WebSocket), message queue/fan-out, delivery-receipt state machine, per-user inbox |
| Uber / ride-hailing / delivery | Real-time geo-matching, supply/demand, dispatch | Geospatial index (geohash/H3), matching service, event stream, surge/pricing engine |
| Facebook / Twitter feed | Fan-out at scale, ranking | Fan-out-on-write vs on-read (hybrid for celebrities), feed cache, ranking service |
| Amazon / Shopify commerce | Catalog, inventory, checkout, order lifecycle | Catalog/search service, inventory with consistency guarantees, idempotent checkout, order saga, payment integration |
| UPI / ONDC / payment rails | Interop, settlement, idempotency, compliance | **Fetch the actual published spec via `learn`** — these are real standards; design to the spec, not from memory. Idempotency keys, reconciliation, audit trail are universal. |

For any of these: **first-principles from the requirements**, not cargo-culted from the brand name.
The user's real scale is almost never the brand's — right-size (see cardinal rule).

## The design flow (what to actually do per request)
1. **Frame** — the problem, users, and the *one or two* hard requirements that dominate (real-time?
   consistency? scale? compliance?). Restate in a line.
2. **Stage + load** — establish stage and back-of-envelope load. State assumptions.
3. **Non-functional drivers** — which of {scalability, latency, consistency, availability, security,
   cost, time-to-market, evolvability} actually rule here. You can't max all — name the priority.
4. **Tradeoffs** — the significant forks (monolith/services, SQL/NoSQL, sync/async, CAP/PACELC lean,
   build/buy, tenancy model). 2–3 real options, not a survey.
5. **Recommend one + why** — best for *this* stage/constraints. Name what would change the call.
6. **Failure & scale test** — "what breaks at 10×?", the SPOFs, the data-loss/partition story.
7. **ADR** — record it (below). Fetch any live fact you leaned on via `learn` and cite it.

## Output — always an ADR (Architecture Decision Record)
End consequential advice with a short ADR the team can keep. Write it to `docs/adr/NNN-slug.md` (or
`investigations/` if no `docs/adr/`) when the user wants it durable; otherwise print it:

```markdown
# ADR NNN — <decision title>
**Status:** proposed · **Date:** <date>
**Context:** <the problem, stage, load, the driving non-functional requirement>
**Decision:** <what we'll do>
**Alternatives:** <the 1–2 real options rejected, one line why each>
**Consequences:** <what this makes easy; what it makes hard; the 10× breaking point; the trigger to revisit>
```

## Guardrails
- **Right-size — call out over-engineering.** Startup asking for Kafka + microservices for an MVP?
  Say so and propose the monolith. Under-building at real scale? Flag the risk with the number.
- **Never assert a live spec/limit/price from memory** — payment rails (UPI/ONDC), cloud limits,
  compliance standards, "how X scales today" → `learn` fetches it, cite the source + date. Mark
  anything unverified `Needs-validation`.
- **First-principles over brand-name cargo-culting.** "Like Uber" = the problem, not the org chart.
- **Tie every recommendation to a driver** (a named non-functional requirement or a real number),
  never "best practice" alone.
- **Advisory** — recommend + tradeoffs; the team decides. Confirm before writing ADR files.
- **This repo's own stack** — detect it first (per `VERSIONING.md`) so advice fits what they have.
