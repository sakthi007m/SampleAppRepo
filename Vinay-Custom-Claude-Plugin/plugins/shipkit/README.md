# shipkit

Internal Claude Code plugin for frontend & mobile teams. Stack-agnostic — works for **React,
Next.js, React Native, and Expo** repos (single app or monorepo). Five jobs:

0. **Create a new project** (`/shipkit:create-project`) — greenfield. Scaffolds a fresh app from
   the official CLI (`create-next-app` / `create vite` / `create-expo-app` / RN community CLI),
   verifies it runs, then hands off to get-it-running + scaffold-workspace. Respects any AI files
   the template already writes (Next/Expo now ship `AGENTS.md`/`CLAUDE.md`).
1. **Get it running** (`/shipkit:get-it-running`) — for a dev/tester with no or partial
   environment. Detects missing tools, prompts + helps install/configure them (auto-runs safe
   steps, pauses before OS-level/admin ones), then verifies the app actually launches.
2. **Scaffold** an AI workspace for any repo (`/shipkit:scaffold-workspace`) — detects the
   stack and greps the repo's real conventions, then writes a tailored `CLAUDE.md` + `SETUP.md` +
   `code/REPOS.md` + `prompts/` + `investigations/`.
3. **Drive an SDLC/agile flow** — plan → build → review → test — with role subagents and a gate
   between phases (`/shipkit:start-story`), plus hooks that enforce guardrails automatically.
4. **Version-aware reference skills** for the stack (React, Next.js, React Native, Expo/EAS,
   store release, Git/GitHub, CI/CD). Each one **detects the target project's installed version
   first** and fetches that version's docs when it's outside the skill's known baseline — so the
   advice matches the repo in front of you, not whatever was current when the skill was written.

All components share four contracts:
- **`ENGINEERING.md`** — reason like a Principal Engineer / SRE: first-principles, root-cause,
  hypothesis-driven debugging, the **OODA loop** for bugs and **Mitigate→Restore→Investigate→
  Prevent** for live incidents, mental models (5 Whys, Inversion, Occam, Pareto), edge cases,
  tradeoffs-before-code, "should we build it?", testing + observability, optimize for security →
  reliability → maintainability → scalability. (Reason deeply; output stays terse per STYLE.md.)
- **`STYLE.md`** — advisory-first, terse (one-line findings, quick Q&A over long essays), signal
  confidence (Verified / Probable / Needs-validation — never fake certainty), write a work-log
  entry to `investigations/` for every bug fix or change, and self-serve knowledge gaps.
- **`GIT.md`** — no AI/co-author trailers, never commit secrets (client work), commit messages
  short & bullet-form framed by project value, reference ticket numbers when given.
- **`VERSIONING.md`** — detect the target project's installed version before giving version-specific
  advice; fetch that version's official docs when it's outside a skill's dated baseline. The
  detected version always wins over a skill's baked-in facts — never assert a fact that doesn't fit.

No hardcoded paths, orgs, or machine-specific setup: the scaffolder detects everything at runtime,
and all tooling (adb, emulator, xcrun, Playwright, package manager) is referenced by name on
`PATH` so it works regardless of where each developer installed things.

**Zero git footprint in your projects.** The scaffold output (CLAUDE.md, ARCHITECTURE.md, prompts/,
investigations/, .claude/skills/, …) is personal AI tooling — the scaffolder adds the exact
generated paths to the target repo's `.git/info/exclude`, so the files are **git-ignored locally**
and never appear in the client repo's tracked files or history. (Want to share them with your team
instead? Remove the lines from `.git/info/exclude` and commit — an explicit opt-in, not the default.)

## What's inside

| Component | What it does |
|---|---|
| **skill** `work` | **Single entry point.** `/shipkit:work` loads all four contracts + a routing map of every capability, detects the project (stack/versions/pkg-manager/git host), then dispatches each plain-English request to the right skill/agent. Start here if you don't want to pick a specific command. |
| **skill** `create-project` | Greenfield scaffolder — creates a new app from the official CLI (`create-next-app` / `create vite` / `create-expo-app` / RN community CLI), runs `create-*@latest` and reports the versions actually installed, verifies it launches, then hands off to get-it-running + scaffold-workspace. Won't overwrite AI files the template ships. |
| **skill** `get-it-running` | Bootstraps a dev/tester's environment from zero — detects the stack + package manager, auto-runs safe steps, pauses on OS-level ones, verifies the app launches, then offers workspace docs (context-first — never clobbers existing good docs). |
| **skill** `scaffold-workspace` | Detects React / Next.js / RN / Expo (and monorepos), greps conventions, writes the workspace docs. Templates are stack-neutral skeletons; stack-specific task recipes are **generated from the repo's real code** (not shipped canned) via `_generate-prompt.md`. Existing good docs are improved on request, not overwritten. |
| **skill** `start-story` | Runs a story through the role subagents with an approval gate between each phase. |
| **skill** `debug` | The entry point for a **broken existing thing** (as `start-story` is for new work). Runs the OODA loop — reproduce → root-cause → fix → verify — checks `investigations/` for past occurrences first, delegates verification to `tester`, and writes the postmortem. Covers web (console/network/hydration) and mobile (Metro/logcat/red-screen). |
| **skill** `deps` | Safe dependency upgrades — batches low-risk minor/patch bumps and verifies; for majors, **fetches the changelog/migration guide and reports breaking changes before touching anything** (version-aware per `VERSIONING.md`, defers to the matching framework skill). |
| **skill** `open-pr` | Composes a PR body from the review / security / a11y / test verdicts (per `GIT.md` — no AI trailers, value-framed, ticket ref), then pushes + opens the PR via the repo's host (`gh` for GitHub, `az` for Azure DevOps). Confirms before the outward-facing push. |
| **skill** `retro` | Closes the learning loop — mines `investigations/` + recent git history for recurring patterns, then **proposes targeted updates to the workspace `CLAUDE.md` conventions** (advisory, you approve each) so the toolkit gets smarter with use. |
| **skill** `meetings` | Drafts agile-ceremony updates **from your real work** — daily standup, weekly status, demo/show-up prep, and a *team* sprint retro — sourced from your uncommitted working changes + recent commits + your GitHub PRs. Also answers ad-hoc "what did I do today / yesterday / on Jul 14" by parsing the date into a git window. Prints ready-to-paste plain-English markdown; **evidence-only** (never invents progress, asks for blockers). Distinct from the code-`retro` skill. |
| **reference skills** `react-web` · `nextjs` · `react-native` · `expo` · `mobile-release` · `git-github` · `ci-cd` · `a11y` · `testing` · `performance` · `state-data` · `docker` | Version-aware best-practice guides. Each **detects the target project's installed version first** (`package.json`/lockfiles/`app.json`/`eas.json`) and, when it's outside the skill's dated baseline, **fetches that version's docs before advising** — so guidance matches the repo, not the skill's write-date. `a11y` = WCAG/keyboard/screen-reader (web + RN); `testing` = the pyramid + RTL/Vitest/Playwright/Detox; `performance` = Web Vitals/bundle/re-renders/RN perf; `state-data` = server-vs-client state, Query/SWR, Zustand/RTK, RHF+Zod; `docker` = containerize the app (Dockerfile/compose/dev container); **orchestration now has its own skill (`kubernetes`)**, with Terraform and specific cloud services still going to `learn`. See `VERSIONING.md`. |
| **skill** `checklists` | **Quality gates that actually run.** Four gates — **dev** (toolchain, env var *names*, build, types, lint, tests, does it start), **pre-merge** (scoped to the diff: coverage, review verdicts, **no secrets in the diff**, safe migrations, contract changes additive-or-versioned, docs), **pre-release** (against a **release build**: full suite + E2E, dependency audit, migrations tested forward *and back*, monitoring, **a tested rollback**, perf vs baseline, per-platform items), **post-release** (error rate, crash-free, adoption, rollout still halt-able). **Runs the repo's own commands and reports real output** — never asks whether your tests pass. Unrunnable → `NEEDS-INPUT`, any `FAIL` blocks the gate. |
| **skill** `release-strategy` | **How to ship it, and how to undo it.** Four questions first (what changed · blast radius · **can we detect a problem** · is the rollback tested). **OTA vs store build** with the runtime-version trap, and the reality that **old app versions live for a long time** (contract changes stay backward-compatible; build the forced-update path before you need it). Rollout patterns matched to blast radius with **halt criteria defined up front**, **feature flags as the fastest incident mitigation**, versioning/build numbers, release trains, a **hotfix path that merges the fix forward**, and rollback per surface — including that a store binary generally **can't** be un-shipped. Mobile, web, desktop, API. |
| **skill** `dotnet` | **Full-stack .NET — a primary stack, auto-applied on detection** (`*.csproj`, `*.sln`, `Program.cs`, `*.cs`). Detects `<TargetFramework>` first (and separates modern .NET from .NET Framework 4.x). ASP.NET Core (minimal APIs vs controllers, middleware order, **never expose EF entities** → over-posting), **DI lifetimes + the captive-dependency bug**, **EF Core** (N+1, `AsNoTracking`, when `IQueryable` materializes, reviewing generated migrations, no auto-migrate in prod), async correctness (`.Result`/`async void`/cancellation), Blazor Server vs WASM, MAUI/WPF, xUnit + `WebApplicationFactory` — plus **pairing .NET with a React/Next/Vite/RN frontend** (the contract seam, JSON casing, `DateTimeOffset`, CORS, deploy order). |
| **skill** `backend` | **The server side.** API contracts (REST/GraphQL/gRPC), **authn vs authz including the per-resource ownership check** (IDOR/BOLA — the most common real API breach), boundary validation, **resilience** (timeouts on every outbound call, backoff+jitter, circuit breakers, no silent failures), caching as a correctness decision, queues, service boundaries (**modular-monolith-first**), observability — and **tracing a request across a UI + backend folder**, where most bugs are contract drift. |
| **skill** `database` | **The data layer, SQL and NoSQL.** Store choice **from the access pattern** (Postgres until measurement says otherwise), modeling + constraints, **indexing for the real query** (leftmost-prefix, covering, partial, the unindexed-FK trap), diagnosing with `EXPLAIN ANALYZE` (and spotting the N+1 that's an *app* fix), transactions/deadlocks, **expand→migrate→contract migrations** that don't break a running app, connection pooling (the serverless connection storm), backups/replicas. |
| **skill** `infra` | **Run it somewhere reliably.** Environment parity (build once, promote the same artifact), **networking diagnosed in layers** (DNS → firewall → TLS chain → proxy → the bind-to-`0.0.0.0` trap → CORS), availability right-sized to what downtime costs, liveness vs readiness, deploy strategies + rollback, config/secrets, monitoring the boring killers — and **cross-OS (Linux/macOS/Windows)**: case-sensitivity breaking Linux CI, CRLF, arch mismatch, per-OS tooling. |
| **skill** `api-tooling` | **Keep the contract honest.** Spec-first vs code-first, a spec worth having (**documented error responses**, accurate nullability, CI linting), Swagger UI in prod as an exposure decision, **collections committed to the repo** with values in a git-ignored env file, **generating the frontend's client from the spec instead of hand-writing types twice**, mocking from the spec, and **contract testing** — preventing the classic "backend green, frontend green, staging broken". |
| **skill** `ui-ux` | **Design method, not decoration.** **Detects the existing design system first** (the strongest decision is one already made), the four questions before any pixel, hierarchy as the core skill, **color as a system with reasons** (neutrals do the work, ramps not values, AA contrast as correctness, never colour-alone meaning, dark mode designed not inverted), the **states that get skipped and become bugs** (empty/loading/error/no-permission), forms, motion, and a **ruthless simplification pass** (remove → defer → group → unify → rewrite → *then* restyle). |
| **skill** `pwa` | **Installable, offline-capable web.** Installability + debugging a refusal, the **service worker lifecycle** behind nearly every confusing PWA bug, caching strategy per resource type, **the worst failure mode — caching HTML/the SW forever, making the app un-updatable remotely — and the kill switch for it**, offline as a design problem, an update prompt that won't reload mid-task, push permission timing, evictable storage, iOS as the deciding constraint. |
| **skill** `desktop` | **Windows/macOS/Linux apps.** **Asks whether it needs to be native at all** (a PWA skips signing, installers, and update infrastructure), then Electron vs Tauri vs MAUI/WPF with real costs. The **security model** (context isolation on, node integration off, narrow `contextBridge`, IPC validated like HTTP), native integration, **auto-update planned before v1**, **signing + notarization** as the release blocker, per-OS packaging, CI matrix per OS. |
| **skill** `python` | **Auto-applies whenever the work touches Python.** Environments + the repo's existing dependency tool (match, don't migrate), `src/` layout, ruff/mypy, **the traps that bite** (mutable defaults, late binding, bare `except`, floats for money, naive datetimes, f-strings in logging), **concurrency chosen against the GIL**, pytest practice. |
| **skill** `node` | **Auto-applies whenever the work touches a Node service** (`express`/`@nestjs/*`/`fastify` in `package.json`, or any server-side JS/TS entry). Detects **Node version, module system (ESM vs CJS), and framework major** first — Express 4 vs 5 changed async error handling outright. The runtime model (**blocking the event loop blocks every request, for everyone**), **async errors** (unhandled rejections kill the process; a rejected promise in an Express 4 `async` handler never reaches error middleware and the request hangs), **middleware order as behaviour** (auth after the route does nothing; a missing `next()` hangs with no log; error middleware needs four args), streams + backpressure, the boring memory leaks, config validated at startup, **graceful shutdown** (readiness flips before the server stops), and perf in payback order. Pairs with `backend`: **`backend` decides what the API should be; `node` decides how it behaves on this runtime.** |
| **skill** `saas` | **Multi-tenant and white-label products — the build, not the choice.** Leads with the one rule: **a cross-tenant leak is a breach, not a bug**, so isolation is enforced **below developer code** (Postgres RLS / ORM global scope / a repository layer) and proven with an explicit cross-tenant denial test — never by remembering a `where` clause. Names the leak paths that survive a correct main path (**background jobs carrying no tenant context**, admin/support bypasses, caches keyed without the tenant, raw-SQL reports and exports, blob paths, a pooled connection keeping the previous tenant's RLS setting). Plus **entitlements not plan-name checks** (survives custom deals and grandfathering), **metering that records raw events and reconciles** (idempotent, auditable, recomputable), the billing lifecycle where bugs actually live (downgrade, dunning, out-of-order webhooks), **white-label as config never a fork**, noisy-neighbour limits, and tenant-tagged logs so "everyone or one customer?" is answerable. |
| **skill** `enterprise` | **What unblocks large deals**, in the order deals actually stall: **SSO** (SAML *and* OIDC — SAML is still what most enterprises use; **never hand-roll it**, and decide JIT provisioning, forced-SSO, break-glass, and deprovisioning up front), security questionnaires answered **honestly** ("planned Q3" survives scrutiny; a false yes destroys the deal at pen-test time), **immutable audit logs** (append-only, actor *including impersonation*, denials as well as successes, exportable to their SIEM), **RBAC on permissions not role names**, SCIM (**deactivate, don't delete**), **data residency as a real architecture** (region-per-deployment — and logs are the forgotten half), SLAs you can actually measure. Advisory: builds capability and flags gaps, **never certifies** (`compliance` owns that). |
| **skill** `security` | **Design-time security** (the `security-reviewer` agent is review-time; `secops` is operate-time — three different jobs). **Threat modeling in four questions** written into the ADR, and the habit that finds real gaps: **assume each layer is already breached and ask what still holds.** Trust boundaries (**client validation is UX, not security**), authn done boringly (never hand-roll password hashing or SAML; `HttpOnly` cookies over `localStorage` tokens; the forgotten surfaces — reset tokens, email change, account enumeration), and **authorization as the place real breaches live** — check the *object* not just the route (`GET /orders/12345` must verify ownership — IDOR is trivially exploitable by changing a number), deny by default, and the bypass paths (background jobs, admin endpoints, nested GraphQL resolvers). Plus injection (**NoSQL is injectable too**), SSRF, **secrets as "a committed secret is compromised — rotate it, don't just delete it"**, crypto you use rather than invent (constant-time comparison, cryptographic randomness — never `Math.random()` for tokens), supply chain, and **secure defaults that are structural, because security that depends on remembering will be forgotten.** Breach response ordered: contain → preserve evidence → scope → rotate → disclose. Never claims something *is* secure. |
| **skill** `secops` | **Pipeline and production practice.** Leads with the rule that decides whether scanning works at all: **a check that blocks the build must be trustworthy enough that a failure is always worth stopping for** — everything else reports until its false-positive rate earns promotion, because a permanently-ignored red check trains the team to ignore red. Per-layer table (secrets, dependency, SAST, container, IaC, license) with block/report guidance, **suppressions requiring a reason and an expiry**. **Hardening CI itself as the production system it is** — no long-lived cloud keys (OIDC instead), least privilege per job, **actions pinned by digest not a movable tag**, fork PRs get no secrets, never interpolate a PR title into a shell command. SBOM for answering *"are we affected?"* in minutes. Then the human half: **alerting people actually trust** (alert on symptoms users feel, page only for what needs a human now, track alert precision, every alert links to a runbook), on-call roles, and blameless postmortems that produce owned actions. **AIOps with a hard boundary — it proposes, humans decide; automation never takes an unattended destructive production action, and a model's confidence is not evidence.** |
| **skill** `kubernetes` | **Opens with the production-incident rule: verify the context first.** `kubectl` is globally stateful — a perfectly correct command runs against whatever context was last selected, with nothing in the command to show it. Non-local needs an explicit yes. Then: **does this project even need K8s** (adopting it because it's expected is how a two-service startup acquires a full-time platform problem), the declarative model, and the two fields that decide reliability — **memory over limit is killed with no warning; CPU over limit is throttled, so it just gets mysteriously slower** — plus the JVM/Node heap-sizing trap. **Probes that cause the outages they prevent** (a liveness probe checking the database restarts every pod when the DB blips). **Debugging in a fixed order by evidence cost**: `describe`'s Events first, then `logs --previous` (a crash-looping container's current log is empty), a STATUS→cause table, and service-unreachable diagnosed by `get endpoints` — empty *proves* a selector mismatch in one command. Rollouts, PDBs, HPA (scaling out doesn't fix a downstream bottleneck), namespaces/RBAC, and **Secrets are base64, not encrypted**. |
| **skill** `native-modules` | **Native code for RN/Expo — starting with "should this be native at all?"** (a native module outlives whoever wrote it and blocks RN upgrades; "native is faster" is not a reason — measure first). Detects **RN version and whether the New Architecture is on** before writing a line, because a legacy bridge module in a New-Arch app fails confusingly. Explains what actually differs (**JSI holds a real reference and can call synchronously; the bridge serializes async messages**) and that **codegen means changing the spec requires a rebuild, not a Metro reload**. Then the boundary bugs: crossing costs more than either side (batch, don't loop), **JS has one number type so 64-bit ids lose precision**, native exceptions crash rather than reject, and **threading — UI work off the main thread works in testing and crashes in the field**. Platform traps that bite in production: **ProGuard/R8 stripping JNI-referenced code so it works in debug and crashes only in release**, missing `Info.plist` usage descriptions (rejection or instant crash), pod re-install, and Expo Go being unable to load custom native code at all. Native crash debugging: the **red screen is not the crash** — get logcat/device logs, symbolicate, isolate the side. |
| **skill** `learn` | **Breadth without weight.** Fetches authoritative knowledge on demand for any topic the dedicated skills don't cover (backend/API, security/OWASP, CI-CD, Postman, software architecture, cloud/infra, even non-eng) — grounds it in real sources, applies it, optionally saves a note. One skill, infinite topics fetched only when needed, instead of a heavy always-loaded skill per subject. |
| **skill** `product` | **The orchestrator — a raw idea → a market-ready product.** Drives the whole journey in **gated phases** (validate → define → design → plan → build MVP → launch → **close the feedback loop**), pulling in every role's lens (PM/owner, architect, eng-lead, engineer, ops, QA, business/CxO, end-user) and conducting the other shipkit skills in order (`product-reviewer`, `architecture`, `integrations`, `compliance`, `i18n`, `start-story`, `mobile-release`, `meetings`). Generates the living doc set (`PRODUCT-PLAN`, `PRD`, ADRs, `ROADMAP`, `TEST-PLAN`, `LAUNCH-PLAN`, `FEEDBACK-LOOP`), builds the MVP, and can render a shareable one-pager. Enforces **ruthless MVP scope** and a hard "no building before the plan is approved" gate. |
| **skill** `integrations` | **Wire a third-party SDK the safe, consistent way** — Firebase, Supabase, Sentry, Datadog, Braze, analytics/push/auth/payments/flags. Carries the durable method (public-vs-secret keys, init-once, **isolate failures so an observability SDK never crashes the app**, consent/privacy, region pinning, native-rebuild awareness) and **fetches each vendor's current, version-matched setup via `learn`** — never wires an API from memory. |
| **skill** `compliance` | **Regulated-domain engineering** — healthcare/finance/high-stakes. The durable method for **audit logging** (log the event, never the sensitive value), **reconciliation** (detect silent divergence), access control, **data residency**, retention, and **evidence for certification** (SOC2/HITRUST/ISO). Gap-checks the codebase and fetches the specific regulation (HIPAA/GDPR/PCI) via `learn`. **Advises on engineering gaps; never certifies** — that's for auditors/legal. |
| **skill** `i18n` | **Internationalize + make region-aware.** Method for translation (externalize strings, no fragment concatenation, ICU plurals), **RTL from the start** (logical properties), locale-aware date/number/currency formatting via `Intl`, detection + fallback — plus **region-aware behavior** (data residency, per-region rollout/legal/consent) which is *distinct* from locale. Detects the installed i18n library first. |
| **skill** `architecture` | **System & product design.** Designs and pressure-tests how a system should be built, **right-sized to its stage** (startup MVP → mid-market → enterprise/regulated) and delivery model (SaaS multi-tenant, white-label, PaaS/IaaS). Carries the durable method — the scaling ladder, back-of-envelope capacity math, tenancy/isolation models, tradeoff frameworks — and **fetches live specs via `learn`** (payment rails like UPI/ONDC, cloud limits, compliance). Names the pattern behind "build something like WhatsApp/Uber/Amazon/Shopify", calls out over-engineering, and ends every consequential call in an **ADR**. |
| **skill** `okrs` | **Outcome-driven engineering goals for leads.** Drafts, reviews, tracks, and scores OKRs — enforcing the rule that a Key Result measures **a change in the world, not a task done** (rewrites "migrate to K8s" → "support 3× traffic with no downtime"), plus the **70/30** business-vs-excellence split, the 2–4 objectives / 2–5 KRs limits, a baseline→target on every KR, and a first-class tech-debt objective. **Cascades** company → dept → team, **tracks weekly against real git/PR/CI/DORA data** (deploy freq, lead time, MTTR, change-failure — reusing the reads `meetings` does), and facilitates honest **0.0–1.0 quarter-end scoring + retro**. Pairs with `perspectives` (eng-lead lens), `meetings`, `retro`. |
| **skill** `perspectives` | Answers through a chosen **role lens** — Staff/Principal engineer, software architect/consultant, PM/PO, eng/team lead, or CxO (CTO/CEO/COO/CFO). Ships the *questions and priorities* each role brings (not stale encyclopedic content) and fetches any facts a lens needs via `learn`. For design reviews, build-vs-buy, or a business/leadership angle. |
| **skill** `company` | Maintains a **company-level project registry** in one user-owned file — each repo's stack, defaults, conventions, and knowledge-source links — so `work` is aware of *all* the company's projects, not just the current repo. Keys/links only, **never secret values** (per `GIT.md`). Register/query projects and shared defaults. |
| **skill** `self-check` | Audits the plugin **itself** for drift — version mismatch across `plugin.json`/`marketplace.json`, stale README/marketplace descriptions, broken cross-refs, missing CHANGELOG entries, strict-validation errors. Run before a release. Advisory. |
| **agents** `planner` / `implementer` / `reviewer` / `tester` / `product-reviewer` / `security-reviewer` / `a11y-reviewer` | SDLC + review personas. Planner/reviewer/product/security/a11y are read-only. `product-reviewer` = "should we build it?" (Phase 0); `security-reviewer` = authz/OWASP/data-exposure; `a11y-reviewer` = keyboard/screen-reader/contrast on UI changes. Tester drives web (Playwright) + mobile (emulator/simulator, adb, xcrun) end-to-end. **Model tier by job weight** (to cut cost without hurting quality): heavy open-ended reasoning — `planner`, `implementer`, `security-reviewer` — runs on **opus**; mechanical/checklist/execution jobs — `reviewer`, `tester`, `product-reviewer`, `a11y-reviewer` — run on **sonnet**. Change a tier only if that role's output quality actually needs it. |
| **hooks** | `SessionStart` (startup/resume) prints a one-line nudge that shipkit is available + whether the repo is scaffolded — **silent on non-frontend folders**, so it never hijacks an unrelated chat (full mode stays opt-in). `PreToolUse` blocks edits to generated dirs (node_modules, .next, dist, build, .expo, android/*/build, ios/Pods) and `.env.local`, and blocks `git add/commit` of secret env files. `PostToolUse` runs `eslint --fix` on changed JS/TS (non-blocking) + keeps `plugin.json`/`marketplace.json` versions in sync. |

All components share four contracts: `ENGINEERING.md` (how to reason), `STYLE.md` (how to
communicate), `GIT.md` (commit/secret rules), and `VERSIONING.md` (detect the target's version and
fetch its docs before giving version-specific advice — never assert a fact that doesn't fit the
installed version).

## Install (internal, private)

> Sharing shipkit with the team? See **[`PITCH.md`](PITCH.md)** — grouped, ready-to-send pitches
> (headline, short teaser, full mixed-team, dev-focused, and lead/manager versions).

Ships in a private marketplace named **`internal-tools`**. Host this marketplace repo on your
team's git host, then teammates run:

```
/plugin marketplace add <git url or owner/repo of this marketplace>
/plugin install shipkit@internal-tools
```

Private-repo access uses each developer's existing git credentials (HTTPS credential helper or
SSH). No org, token, or path is baked into the plugin.

### Develop / test locally (no install)
```
claude --plugin-dir <path-to>/plugins/shipkit
```
After edits, run `/reload-plugins` (skills reload live; agents/hooks need the reload).
Validate before distributing: `claude plugin validate <path-to>/plugins/shipkit --strict`.

## Usage

**One entry point (recommended):** type `/shipkit:work`, then just say what you need in plain
English. It loads the whole toolkit + the shared contracts, detects your project (stack, package
manager, versions, git host), and routes each request to the right skill/agent — so you don't have
to remember which of the specialist commands to pick.

```
/shipkit:work                           # ← start here: load everything, then just ask
```

Or invoke a specialist directly when you know what you want:
```
/shipkit:create-project                 # scaffold a brand-new app (Next/Vite/Expo/RN)
/shipkit:get-it-running                 # bootstrap the environment + launch the app
/shipkit:scaffold-workspace [path]      # scaffold docs for the current (or given) repo
/shipkit:start-story <the story>        # run a story through plan→build→review→test
/shipkit:debug <the bug>                # diagnose + fix a broken thing (OODA loop)
/shipkit:deps                           # safe dependency upgrades (majors: changelog first)
/shipkit:open-pr                        # compose + raise the PR from the review/test verdicts
/shipkit:retro                          # mine investigations/ → propose CLAUDE.md conventions
/shipkit:meetings [standup|weekly|demo|retro]  # draft a ceremony update from git+PRs+working changes
/shipkit:meetings what did I do yesterday      # ad-hoc: summarize any day/range from your work
/shipkit:product I have an idea: <your idea>     # orchestrate idea → market-ready product (gated phases)
/shipkit:okrs write our OKRs / track / score     # outcome-driven eng goals, tracked vs real DORA data
/shipkit:architecture design a system like <X>  # system design, scaling, tenancy, build-vs-buy → ADR
/shipkit:integrations add <Firebase|Supabase|Sentry|…>  # wire a 3rd-party SDK safely (keys, init, isolate)
/shipkit:compliance <HIPAA|GDPR|audit|reconciliation>   # regulated-domain gap-check (advises, never certifies)
/shipkit:i18n add translations / RTL / region-aware     # internationalize + region-aware behavior
/shipkit:backend design this API / add auth / queue it   # server side: contracts, authz, resilience
/shipkit:database schema / slow query / migration        # SQL + NoSQL: model, index, migrate safely
/shipkit:infra deploy / networking / availability        # cloud + local, DNS/TLS, rollback, cross-OS
/shipkit:api-tooling swagger / postman / generate client # keep the FE↔BE contract honest
/shipkit:ui-ux design this screen / simplify / colors    # hierarchy, color system, states, cleanup
/shipkit:pwa make this installable / offline / push      # service worker, caching, update flow
/shipkit:desktop package for Windows/Mac/Linux           # Electron vs Tauri vs MAUI, signing, updates
/shipkit:checklists <dev|pre-merge|pre-release|post-release>  # a gate that RUNS the repo's own checks
/shipkit:release-strategy how should we ship this        # OTA vs build, rollout %, flags, rollback
/shipkit:expo dev client / config plugin / SDK upgrade   # Expo+EAS: CNG, OTA-vs-rebuild, variants
/shipkit:self-check                     # audit the plugin itself for drift (before a release)
/shipkit:learn <topic>                  # fetch authoritative knowledge for an uncovered topic
```
The reference skills (`react-web`, `nextjs`, `react-native`, `expo`, `native-modules`,
`mobile-release`, `git-github`, `ci-cd`, `a11y`, `testing`, `performance`, `state-data`, `backend`,
`database`, `infra`, `kubernetes`, `security`, `secops`, `saas`, `enterprise`, `api-tooling`,
`ui-ux`, `pwa`, `desktop`) and role agents also
**auto-trigger** when a task matches their description — and `dotnet` / `python` / `node` apply
**automatically** whenever the work touches a .NET, Python, or Node project —
or invoke/@-mention one explicitly (e.g. `@reviewer look at my diff`). Every reference skill detects
your project's installed version first (see `VERSIONING.md`).

## Notes
- Want live git/issue integration (GitHub, Azure DevOps, Jira)? Add the relevant MCP server to
  your own project or user config — it's intentionally NOT bundled, so no org is hardcoded here.
- The scaffolder never commits or pushes; it writes files and reports. You review and commit.
