---
name: learn
description: Fetch authoritative knowledge on demand for topics the loaded skills don't cover — backend/API, security/OWASP, CI-CD, architecture, cloud/infra, even non-eng. Use when a task needs knowledge shipkit has no dedicated skill for. Grounds answers in real sources (never guessed) and can save a note to avoid re-fetching.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, AskUserQuestion
---

# Learn (fetch knowledge on demand)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (never guess — validate against real sources) and
`${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, signal confidence). This is shipkit's **breadth without
weight**: instead of shipping a heavy skill for every possible topic (each costing tokens every
turn), this one skill fetches what's needed *when* it's needed and applies it. That is the plugin's
"if no knowledge, go get it" rule, made explicit.

Use it for any topic outside the dedicated skills — backend/API design, GraphQL, Postman/Newman,
security (OWASP, authz, secrets), CI-CD/pipelines, cloud/infra, databases, software/system
architecture, testing tools, standards/certifications, even product/business framing — anything a
task legitimately needs.

## Step 0 — Is a dedicated skill already better?
If a loaded specialist owns the topic, use IT, not this (frontend web → `react-web`/`nextjs`; mobile
→ `react-native`/`expo`; a11y/testing/perf/state → those skills; git/CI → `git-github`/`ci-cd`;
**system/product design, scaling, tenancy, build-vs-buy → `architecture`**; **wiring a 3rd-party SDK
(Firebase/Supabase/Sentry/Datadog/Braze) → `integrations`**; **HIPAA/GDPR/SOC2/audit/reconciliation/
data-residency → `compliance`**; **translations/RTL/region-aware → `i18n`**). `learn` is for the gaps
*between* them — and those skills call `learn` for the live specs they need (a vendor's current API, a
regulation's text, a locale rule). Don't duplicate a specialist.

## Step 1 — Pin down what's actually needed
State the concrete question in one line (what decision/output depends on it). Note the project
context that constrains the answer (stack, versions, constraints) — a generic answer is often wrong
for the specific repo. If the ask is broad/ambiguous, ask one crisp question before fetching.

## Step 2 — Fetch from authoritative sources (don't answer from memory)
Prefer primary/official sources; cross-check when stakes are high:
- **Official docs / specs** first (the framework, RFC, OWASP, cloud provider, tool's own site).
- **Reputable secondary** (well-known guides) only to fill gaps — note it's secondary.
- Get the **current** state (things move; per `VERSIONING.md`, date what you find). Prefer the
  version/edition that matches the project.
Say what you consulted (source + roughly when) so the user can judge trust. If you truly can't fetch
(no network), say so and mark the answer `Needs-validation` — don't invent.

## Step 3 — Apply it to THIS task
Translate the knowledge into the concrete action/recommendation for the repo in front of you — not a
generic essay. Keep the plugin's posture: advisory first, tradeoffs named, terse output. Flag
security/irreversible implications.

## Step 4 — Optionally persist it (so it's not re-fetched)
If the knowledge is reusable for this project, offer to record it (the user decides where):
- A note in `investigations/` (a gotcha, a decision + why), or
- A line in the workspace `CLAUDE.md` conventions (via `retro`/`scaffold-workspace`) if it's a
  standing convention.
Don't write files unasked. This is how a one-time fetch becomes durable team knowledge.

## Notes
- **Grounded, not guessed** — the whole point is fetching real sources. A confident-sounding answer
  from memory on an unowned topic is exactly what this skill exists to prevent.
- **Stay in scope of the task.** shipkit is a frontend/mobile engineering toolkit; `learn` lets it
  reach adjacent topics when a task needs them — not a reason to wander off into unrelated territory.
- Cheap by design: one skill, one description, infinite topics fetched on demand.
