# Changelog

All notable changes to **shipkit**. Format loosely follows [Keep a Changelog]; versions follow
the `version` field in `.claude-plugin/plugin.json` (kept in sync with the marketplace entry).

## [0.24.0]

Renamed the plugin, and doubled the agent roster from 7 to 13. Agents cost nothing until invoked
(unlike skill descriptions, which are a fixed per-turn cost), so depth here is close to free.

### Changed
- **`frontkit` → `shipkit`.** The old name said *frontend* while the plugin had grown to cover
  backend, database, infra, Kubernetes, security, SaaS, and .NET — it undersold itself to anyone
  evaluating it. The command is now **`/shipkit:work`**. 134 references across 23 files plus the
  directory; git tracked all 86 files as renames, so history is preserved.
- **`implementer`, `planner`, `tester` deepened** (29/32/34 → 66/60/62 lines). They do the actual
  work but were the thinnest agents, inheriting none of the depth added to the contracts. Now:
  `implementer` reads the existing pattern before writing, reuses before adding, never adds a
  dependency unasked, and must **run the repo's own checks and report the real result**;
  `planner` adds **how it gets undone** and **which steps are one-way**, rollout order across
  layers, and "should we build this?" before "how?"; `tester` prioritises **failure paths over the
  happy path**, keeps long-running output in a **visible terminal**, stays local, and tries
  alternatives before declaring something unverified.

### Added — six agents
- **`performance-reviewer`** — N+1 queries, unbounded results, blocking work on the request path,
  cache keys missing a variable they depend on, render cost, bundle growth. **Every finding states
  the scale at which it breaks**, so a loop over 5 config items isn't flagged like one over
  user-supplied rows.
- **`db-reviewer`** — migration safety. Destructive operations, **locks on large tables**, backfills
  fused into schema migrations, and the check most often missed: **during a deploy old and new code
  run at once**, so a `NOT NULL` column the old code doesn't write breaks the running app. Detects
  the engine first, since locking behaviour differs sharply between Postgres and MySQL.
- **`api-contract-reviewer`** — breaking changes for consumers. Removed/renamed fields, narrowed
  types, new required inputs, changed status codes or error shapes, and the most dangerous class:
  **changed defaults or semantics, where the signature looks identical**. Severity keyed to the fact
  that **shipped mobile clients run months-old versions and can't be forced to update**.
- **`refactorer`** — restructuring with one hard rule: **behaviour must not change.** A bug found
  mid-refactor is reported, not fixed in the same pass, because a mixed diff is unreviewable and
  unrevertable. Requires a green test run before *and* after as proof, refuses to delete code it
  can't explain (checks `git log -S` first), and won't merge coincidentally-similar code.
- **`docs-writer`** — docs that match the code. **Verifies every command, path, and version against
  the repo before writing** — a README with a wrong script costs the reader their first ten minutes.
  Future-proof phrasing (no "currently"/"for now"), one canonical place per fact, and prefers
  generated over hand-written for anything machine-knowable.
- **`migration-planner`** — sequences a risky change into independently safe steps via
  **expand → migrate → contract**, with per-step rollback and an explicit **point of no return**.
  Leads with the constraint people forget: old and new code run simultaneously during every deploy.
  Also says plainly when a change is small enough to skip the ceremony.

## [0.23.1]

Drift audit follow-up: per-turn context had grown ~50% across 0.20–0.23. Trimmed without losing
capability.

### Changed
- **`RUNTIME.md` and `STYLE.md` got `END CORE` markers.** Both loaded whole, every turn (164 and 143
  lines). The rules that govern *every* command or reply stay in core; the reference detail — exact
  question wording, the `CLAUDE.md` ports table, tunnel mechanics, the work-log format — moved below
  the marker with a compact summary left in core. Still read on demand; **nothing removed.**
  Contracts now cost **467 lines/turn, down from 527.**
- **The 7 new skills' descriptions trimmed ~23%** (5,147 → 3,939 chars). Cut connective prose
  ("carries the durable method and fetches specifics via learn") while **keeping every literal string
  a developer would actually type** — `CrashLoopBackOff`, `OOMKilled`, "unhandled rejection",
  `TurboModule`, `SCIM`, `IDOR`, `SBOM`, "white-label". A description is the only thing the router
  matches on, so nouns and symptoms stay; explanation goes. Verified each trigger still present.
- **`STYLE.md` — "two audiences, two registers" is now its own rule**, not a parenthesis. The
  plugin's own files are written dense *for the model*; replies to the developer are **plain, short,
  common words**, and the compressed style must never leak into chat. Explicitly subordinate to
  "terse ≠ lossy": if plain English needs an extra line, take the line.
- **`ENGINEERING.md` — "prove it" promoted to a hard gate.** "Validate assumptions" existed as
  reasoning advice; it's now a rule with teeth: **never infer a name, path, flag, API, or version
  from memory when it can be read** — grep it. Say which of three states every claim is in (verified
  / probable / unverified), **never proceed as if an unverifiable thing were verified**, and never
  act on an unproven assumption whose failure is expensive or hard to undo. Notes that most wrong
  answers come from the one detail that looked too obvious to check.
- **`STYLE.md` — read the developer's tone.** A table mapping how they're writing to what they need:
  **urgent** → lead with the action, explain after; **frustrated** → confirm understanding in one
  line, don't over-apologize; **exploring** → recommend with the tradeoff; **learning** → explain the
  mechanism (depth earns its tokens here); **terse/expert** → match it, no teaching; **unsure** → one
  grounded question. Match their vocabulary. **Urgency changes the shape, never the accuracy** — a
  confident wrong answer costs more when things are already broken. A repeated question means the
  first answer didn't land: answer it differently, don't repeat it louder.
- **`ENGINEERING.md` — a blocked check is the start of the problem, not the answer.** Previously the
  rule was "say why and mark it unverified", which permitted stopping at the first failure. Now an
  escalation ladder: **find another way to get the same evidence** (a different runtime, `npx`/`uvx`,
  reading the file the tool would have read, checking by hand — most "can't verify" is solvable in
  one more try), then **get partial evidence and say exactly what it covers**, and only then surface
  it. When surfacing, a few plain lines carrying the five W's — **what** couldn't run (their words,
  not the raw error), **why** it's blocked, **what it would have proven** (the real risk), **what you
  did instead** and its limits, and **whether you actually need them**. If the risk is low or already
  covered, state it and move on rather than turning it into a request — asking for help you don't
  need costs their time too. Written after this exact failure: the plugin validator was reported
  "not available" without checking, when the CLI was installed the whole time.
- **`STYLE.md` — capture stated preferences and decisions** so they're not re-asked next session.
  The work-log covered *changes*; this covers conventions, "we always/never do X", tool choices, and
  corrections to how you work — written to `CLAUDE.md` or `investigations/`, with a one-line note
  that you saved it.

## [0.23.0]

Native code authoring, and making code review robust across the layers where mistakes are hardest to
undo.

### Added
- **`native-modules` skill — writing native code for RN/Expo.** Opens with **"should this be native at
  all?"** — a native module means two implementations, two toolchains, two crash surfaces, a rebuild
  per change, and it outlives whoever wrote it while blocking RN upgrades. *"Native is faster"* is not
  a reason; most perceived slowness is JS-side rendering (`performance`).
  **Detects the RN version and whether the New Architecture is enabled before writing a line**, since a
  legacy bridge module in a New-Arch app (or the reverse) fails in confusing ways. Explains the real
  difference — **JSI lets JS hold a reference and call synchronously with no serialization, while the
  bridge exchanges async serialized messages** — and the practical consequence: **codegen means a spec
  change needs a rebuild, not a Metro reload.** Then the boundary bugs: crossing costs more than either
  side (one batched call beats a call per item), **JS has a single number type so 64-bit ids lose
  precision and must be passed as strings**, an uncaught native exception crashes rather than rejecting
  a promise, and **threading — UI work off the main thread is undefined behaviour that passes testing
  and crashes in the field**, alongside init races and events emitted after teardown. Platform traps
  chosen for how often they reach production: **ProGuard/R8 stripping JNI-referenced code, so it works
  in debug and crashes only in release**, missing `Info.plist` usage descriptions (store rejection or
  instant crash), pod re-install after native dependency changes, and **Expo Go being unable to load
  custom native code at all** — that needs a dev client and a config plugin, not hand-edited `ios/`
  which `prebuild` overwrites. Native crash debugging: **the JS red screen is not the crash** — get
  logcat/device logs, note debug vs release, symbolicate, isolate which side is wrong.

### Changed
- **`reviewer` agent — a layer-specific pass.** Its priority list was implicitly application-code
  shaped, so a diff touching a migration, Dockerfile, K8s manifest, or CI workflow got reviewed as
  ordinary code — and those carry the least-reversible mistakes. Adds a table keyed on what the diff
  actually touches: **migrations** (reversible? locks a large table? does old code still run against
  the new schema mid-rollout?), **API contracts** (**old mobile clients live for a long time** — a
  removed field or narrowed type is Critical unless additive or versioned), **Dockerfiles** (secrets in
  build args/layers, root user, unpinned base), **K8s manifests** (missing requests/limits, a liveness
  probe checking a dependency, base64 Secrets), **CI workflows** (fork PRs with secrets, unpinned
  actions, interpolated input in a shell step), **IaC** (public ingress, a plan that would
  destroy-and-recreate a stateful resource), and **multi-tenant code** (a query or cache key missing
  the tenant scope is **Critical** — a leak path, not a style issue). Also requires stating what could
  **not** be verified rather than implying it's fine.
- **`security-reviewer` agent — expanded from a 30-line stub.** Reordered around **what actually gets
  exploited**, led by **object-level authorization (IDOR)**: a valid session plus an id from the URL is
  not authorization, and a route-level check with no ownership check is the most commonly exploited web
  flaw. Adds the **bypass paths** where a correct main path proves nothing (background jobs with no
  request context, admin/internal endpoints, bulk operations, nested GraphQL resolvers, raw-SQL
  exports, webhooks), **tenant scoping as Critical**, the less-obvious injection surfaces (string-built
  `ORDER BY`, NoSQL objects arriving where strings were expected, SSRF via a user-supplied URL), and
  auth mechanics (`localStorage` tokens, missing revocation, `Math.random()` for security-bearing
  values). Now shares `reviewer`'s severity discipline — **a finding with no concrete exploit path is a
  Suggestion, not a Critical**, because inflation trains people to ignore security review — and must
  say what it could not check. Design-level questions are handed to the `security` skill.
- **`work` routes to `native-modules`**; `react-native` and `expo` cross-link to it.

## [0.22.0]

The security and operations half. Security was two passing mentions and a 30-line review agent;
Kubernetes was deliberately routed to `learn`. Both are now owned, and split by *when* they apply.

### Added
- **`security` skill — design-time security**, complementing the existing `security-reviewer` agent
  (review-time) and the new `secops` (operate-time). Three distinct jobs, deliberately not merged: the
  agent must stay short and scannable per-PR; design theory there would be skipped.
  **Threat modeling in four questions** (assets · who wants them and what they can already do · how
  they'd get them · what happens if they do), written into the ADR — plus the habit that finds real
  gaps: **assume each layer is already breached and ask what still holds.** Then trust boundaries
  (**client-side validation is UX, not security**; allow-list over deny-list), authentication done
  boringly (never hand-roll password storage; `HttpOnly` cookies over `localStorage` tokens; a JWT you
  can't revoke is a liability; the forgotten surfaces — reset tokens, email change, enumeration), and
  **authorization as where real breaches come from**: check the *object* not just the route — a valid
  session plus `GET /orders/12345` must verify ownership, and missing that is an IDOR exploitable by
  changing a number. Names the bypass paths (background jobs, admin endpoints, bulk operations, nested
  GraphQL resolvers). Plus injection with the less-obvious cases (**NoSQL is injectable** when an
  object arrives where a string was expected; `ORDER BY` needs an allow-list), SSRF against cloud
  metadata, **secrets** (`a committed secret is compromised — rotate it, don't just delete it`;
  rotation must be possible without downtime or it won't happen when it urgently should), crypto used
  rather than invented (constant-time comparison; **never `Math.random()` for tokens**), supply chain,
  and **secure defaults enforced structurally — because security that depends on remembering will be
  forgotten.** Breach response ordered contain → preserve evidence → scope → rotate → disclose, with
  customer-data exposure escalated to a human, never quietly patched.
- **`secops` skill — pipeline and production practice.** Leads with the rule that decides whether
  scanning works at all: **a check that blocks the build must be trustworthy enough that a failure is
  always worth stopping for.** Everything else reports without blocking until its false-positive rate
  earns promotion — a permanently-failing or permanently-ignored check trains the team to click past
  red. Per-layer guidance (secrets · dependency · SAST · container · IaC · license) on what should
  block, with **suppressions requiring a reason and an expiry** so the suppression list doesn't quietly
  become the policy. **Hardening CI as the production system it is**: no long-lived cloud keys (OIDC),
  least privilege per job, **third-party actions pinned by digest rather than a movable tag**, fork PRs
  get no secrets, and never interpolate a PR title into a shell command. SBOM framed by its real value
  — answering *"are we affected?"* in minutes rather than days. Then the human half, where most
  monitoring fails: **alerting people trust** (alert on symptoms users feel not causes like CPU; page
  only for what needs a human now; **track alert precision and delete rules that are mostly false
  positives**; every alert links to a runbook), on-call with distinct command/communicate/investigate
  roles, and blameless postmortems producing owned, dated actions. **AIOps with a hard boundary:
  it proposes, humans decide — automation never takes an unattended destructive production action,
  a model's confidence is not evidence, and anomaly detection is near-useless without a telemetry
  baseline, so fix the signal before buying the tool.**
- **`kubernetes` skill.** Opens with the highest-consequence rule in the plugin: **verify the context
  before every command.** `kubectl` is globally stateful, so a perfectly correct command runs against
  whatever context was last selected — possibly production, with nothing in the command itself to
  indicate it. Non-local requires an explicit yes (`RUNTIME.md`). Then **whether the project needs K8s
  at all** (adopting it because it's expected is how a two-service startup acquires a full-time
  platform problem), the declarative model, and **the two fields that decide reliability**: memory over
  the limit is **killed with no warning**, CPU over the limit is **throttled** — so the symptom is
  unexplained latency with normal-looking graphs, plus the JVM/Node trap of sizing a heap to the node's
  memory instead of the limit. **Probes that cause the outages they're meant to prevent** (a liveness
  probe checking the database restarts every pod when the database blips, turning a degraded dependency
  into a restart storm). **Debugging ordered by evidence cost, not likelihood**: `describe`'s Events
  first, then `logs --previous` (a crash-looping container's *current* log is empty), a STATUS→cause
  table, and service-unreachable diagnosed by `get endpoints` — empty output *proves* a selector
  mismatch in one command. Plus rollouts and the fact that `rollout undo` reverts the workload but not
  migrations, PDBs, HPA (scaling out doesn't fix a downstream bottleneck), namespaces/RBAC, the
  default-mounted ServiceAccount token, NetworkPolicy being default-allow, and **Secrets being
  base64-encoded, not encrypted**.

### Changed
- **`work` routes security by *when it applies*** — design (`security`) vs diff review
  (`security-reviewer` agent) vs pipeline/production (`secops`) — and routes Kubernetes work to the
  new skill with the context-verification warning attached.
- **`docker` and `infra` cross-link** to `kubernetes`/`secops`/`security`. `docker`'s scope line
  previously sent orchestration to `learn`; that routing is now stale and points at the real skill.

## [0.21.0]

Fills the three biggest knowledge gaps for this team's actual work: Node services (the primary stack
with no skill of its own), and the business model the products are sold under — multi-tenant SaaS and
enterprise buyers.

### Added
- **`node` skill — server-side JS/TS, auto-applied on detection** (`express`/`@nestjs/*`/`fastify`, or
  any server-side JS entry), matching how `python` and `dotnet` already work. JS was the primary stack
  with 4 passing mentions and no owner.
  **Detects three things first, because each flips the correct answer**: Node version, module system
  (ESM vs CommonJS), and framework major — **Express 4 does not forward async errors to error
  middleware, Express 5 does**, so version-blind advice is wrong half the time (`VERSIONING.md`).
  Covers the runtime model (**blocking the event loop blocks every request for everyone** — a 200 ms
  sync loop is total unavailability, not a slow request), **async error handling** as the top source of
  production incidents (unhandled rejections kill the process; `try/catch` misses throws in
  non-awaited promises; `Promise.all` loses the rest on first rejection), **middleware order as
  behaviour** (auth after the route does nothing; a missing `next()` hangs the request with no log;
  Express error middleware needs four args or it silently isn't one), streams + backpressure via
  `pipeline()`, the boring memory leaks (per-request listeners, unbounded module-scope caches),
  config validated at startup, **graceful shutdown with readiness flipped first**, and performance in
  payback order (N+1 first, micro-optimizations last). Split from `backend` explicitly:
  **`backend` decides what the API should be; `node` decides how it behaves on this runtime.**
- **`saas` skill — building multi-tenant and white-label products.** `architecture` already *chose*
  tenancy models in one bullet each; nothing covered *building* them.
  Leads with the rule everything serves: **a cross-tenant leak is a breach, not a bug** — so isolation
  is enforced **below the code developers write** (Postgres RLS, ORM global scopes, or a repository
  layer), never by remembering a `where` clause, and is proven by an explicit **cross-tenant denial
  test**. Names the leak paths that survive a correct main path: **background jobs and cron, which
  carry no request context** (the most common), admin/support bypasses, **caches keyed without the
  tenant**, raw-SQL reports and exports that skip the ORM scope, blob storage paths, and a pooled
  connection retaining the previous tenant's RLS setting. Plus **entitlements over plan-name checks**
  (`can(tenant,"export_csv")` survives custom deals and grandfathering; `plan === "pro"` doesn't),
  **metering that records raw idempotent events and reconciles against invoices** rather than
  incrementing an unauditable total, the billing lifecycle where bugs actually live (downgrade,
  dunning, out-of-order webhooks), **white-label as configuration and never a per-client fork**,
  per-tenant rate limits and the outlier tenant with 100× the data, and **tenant-tagged logs/traces**
  so "broken for everyone or one customer?" — the first question in every incident — is answerable.
- **`enterprise` skill — what unblocks large deals**, ordered by how often each actually blocks.
  **SSO** first (SAML *and* OIDC — supporting only OIDC blocks deals since most large enterprises are
  still SAML; **never hand-roll it**, and decide JIT provisioning, forced-SSO, break-glass, and
  deprovisioning before launch, not during an escalation). Then **security questionnaires answered
  honestly** — "planned, Q3" survives scrutiny while a false "yes" surfaces at pen-test time and costs
  the deal and the relationship. Then **immutable audit logs** (append-only, actor *including who was
  impersonating*, denials as well as successes, exportable to the customer's SIEM), **RBAC checked on
  permissions not role names**, **SCIM that deactivates rather than deletes** (deletion destroys the
  audit trail), **data residency as a real architectural commitment** (region-per-deployment — and
  **logs are the forgotten half** of a residency requirement), and SLAs instrumented before they become
  contractual. Advisory: builds capability and flags gaps, **never certifies** — `compliance` owns
  regulatory framing, and only an auditor certifies.

### Changed
- **`work` routes to all three**, including the `node` auto-apply trigger and the `architecture` →
  `saas` handoff (*architecture chooses the tenancy model; saas builds it*).
- **`architecture` and `backend` cross-link** to the new skills so they're reachable from any entry
  point — `backend` now also names the runtime split with `node`/`python`/`dotnet`.

## [0.20.0]

Tightens what the developer *sees* and what the plugin is *allowed to run*. Two complaints drove this:
chat output was too long to skim, and commands that produce logs ran where the developer couldn't
read them.

### Added
- **`RUNTIME.md` — a fifth shared contract, loaded by `work` alongside the other four.** Owns command
  execution, where the previous contracts owned reasoning, tone, commits, and versions.
  - **Say what it does first.** One plain line before anything that installs, builds, starts a
    server, or changes state — naming the blast radius (files, port, service, DB). Read-only trivia
    (`git status`, `ls`) stays silent; destructive actions still require a yes, not just a warning.
  - **Localhost-first, production never by default.** Before any command carrying a host, URL,
    connection string, profile, or environment flag, **check where it actually points** — anything
    non-local stops and asks. Explicitly covers the sticky-context trap (`docker context`,
    `kubectl`, `aws`/`az`/`gcloud` profiles), where a command that looks entirely local targets
    production with no visible evidence. A key in `.env` is **not** permission to hit the service
    behind it, and read-only calls against shared resources still get a heads-up — they cost money,
    hit rate limits, and land in audit logs.
  - **Terminal visibility — the fix for "I can't see those logs again".** Commands are split by
    property, not taste: **finite and only the verdict matters** (type check, one test file, `npm ls`)
    runs in-tool and reports the conclusion; **long-running, streaming, or interactive** (dev servers,
    watchers, `docker compose up`, Metro, tunnels, native builds) goes to a **visible VS Code terminal**
    with the exact command, what "working" looks like, and the URL — never captured in-tool where
    output is truncated and unscrollable. Also: don't start a second server on a taken port, and
    re-run visibly rather than guessing from a truncated failure.
  - **Ports & URLs — asked once, saved, then always shown.** Detected from the repo, confirmed by the
    developer, written to `CLAUDE.md` (workspace root in a multi-project folder). Every start or
    debug prints the clickable `→ http://localhost:5173` rather than making them look it up; a taken
    port names its likely owner instead of a generic EADDRINUSE explanation.
  - **Cloudflare tunnels — documented and offered, never auto-started.** States when a tunnel is
    genuinely needed (webhooks, OAuth redirects, a physical device, sharing a preview) versus when
    localhost or a LAN IP already suffices, gives the exact `cloudflared` command with the exposure
    stated, and **waits for a yes** — a tunnel publishes a local port to the internet. Quick-tunnel
    URLs are marked ephemeral so a saved one is never trusted after a restart.

### Changed
- **`STYLE.md` — the terseness rules got a number and a shape.** The principles were already there
  ("minimum tokens", "output short") but principles lose to habit, so: a **hard ceiling of ~6 lines**
  for a normal reply, a **default output shape** to match, no preamble/recap/sign-off, one question
  at the end or none, and never explaining the same thing twice in two forms.
- **`STYLE.md` — "terse ≠ lossy".** Compression deletes filler, never facts. What survives at any
  length: what changed and **where** (`file:line`), what was **run** and its real outcome, anything
  that **failed or is unverified**, anything **destructive**, decisions made on the developer's
  behalf, and assumptions proceeded on. If a fact doesn't fit the budget, **the budget yields**.
- **`ENGINEERING.md` — comments must be future-proof and carry project-wide context.** Brevity and
  why-not-what were already covered; these two weren't.
  **Future-proof:** no time-relative words ("currently", "for now", "temporary", "new") — they're
  true when written and silently false months later. Say the condition instead (`// remove when Node
  18 is dropped`, not `// temporary Node 18 workaround`), give every deliberate workaround an **exit
  condition**, and never reference the conversation or ticket that produced it — the next reader has
  none of that context.
  **Project-wide:** name the invariant other code depends on, and **point at the other end of a
  coupling** (`// must match the status enum in api/models/order.py`). Cross-boundary links are
  invisible to any local reading of the file, so the comment is the only place they exist. One line,
  at the seam; if it needs a paragraph it belongs in `investigations/` with a pointer left behind.
- **`STYLE.md` — end-of-task summaries capped at 4 lines.** The biggest source of wall-of-text: a
  finished task invites a recap of work the developer just watched. Now **what changed · where · does
  it work · what's next**, in words any engineer, architect, or DevOps reader parses at a glance —
  say what a thing *does*, never its internal name. Numbers over adjectives; "checked, none found, no
  changes" is a complete summary, not something to pad.
- **`STYLE.md` — the budget now covers QUESTIONS, not just answers.** Questions were ballooning into
  paragraph-long options while replies stayed short. Now: question ≤ 1 line, options ≤ 6 words with
  one line of meaning, 2–3 beats 4, previews only when something must be visually compared. Crucially
  **short ≠ stripped** — the question must still carry what the developer asked *in their words*,
  what you already found, and the constraint that makes it a real choice. **Search before asking**:
  grep the repo and git history first, then ask with the evidence (*"no `foo` here; closest is `bar`,
  12 refs"*) — a question showing its work gets a one-word answer.
- **`work` — never widen scope silently.** If a request could mean the current repo or also sibling
  projects, **ask, and default to the narrow reading**. Touching an unnamed project is worse than one
  extra question.
- **`work` loads `RUNTIME.md`** in the same single orientation call (no extra round trip), detects
  candidate ports during the project scan, shows them in the orientation line, and adds **Step 2.6** —
  ask-once for ports and tunnel URLs, deferred to the first moment a port actually matters rather
  than front-loading a question onto every session start.
- **Execution skills now cite `RUNTIME.md` with the specific trap each one hits:**
  `get-it-running` (dev server to a visible terminal), `docker` (verify the active context; compose
  logs are long-running), `infra` (every cloud CLI verifies its target; non-local waits for a yes),
  `expo` (`expo start` is interactive — QR and live errors need a real terminal; OTA/submit reaches
  real users), `debug` (reproduce locally; never mutate shared state to test a theory), `checklists`
  (gates are local and read-only — a gate that needs a shared environment is `NEEDS-INPUT`).
- **`scaffold-workspace` writes the `## Ports & URLs` block** into the generated `CLAUDE.md` —
  detected from `vite.config`/`next.config`/package scripts/`docker-compose`/`launchSettings.json`
  and `.env.example` key *names*, then confirmed with the developer before writing.

## [0.19.0]

Closes the loop from "it's built" to "it shipped safely". Adds gates that **actually run**, the
release decision as a first-class thing, and real depth on Expo — the team's primary mobile stack.

### Added
- **`checklists` skill — quality gates that run, not forms.** Four gates: **dev** (toolchain, env var
  *names*, build, types, lint, tests, does it start, branch currency), **pre-merge** (scoped to the
  diff — coverage of changed behavior, `reviewer`/`security-reviewer`/`a11y-reviewer` verdicts, **no
  secrets in the diff**, no debug leftovers, safe migrations, additive-or-versioned contract changes,
  docs, commit convention), **pre-release** (run against a **release build, not a dev build** —
  full suite + E2E, dependency audit, no secrets in the bundle, migrations tested forward *and* rolled
  back, monitoring and health checks, **a tested rollback**, performance vs baseline, plus
  platform-specific items for mobile/web/desktop/API), and **post-release** (error rate, latency,
  crash-free, adoption, rollout still halted-able — the gate teams skip and then hear about from
  users). **The core rule: run the repo's own commands and report the real output — never ask the user
  whether their tests pass.** Anything unrunnable is `NEEDS-INPUT`, never a silent pass; any `FAIL`
  blocks the gate; inapplicable items are `N/A` with a reason rather than padding the pass count.
- **`release-strategy` skill — how to ship it, and how to undo it.** Leads with four questions (what
  changed · blast radius · **can we even detect a problem** · how do we undo it, and has that been
  tested). Covers the **OTA-vs-store-build decision** with the trap that matters — publishing an update
  to a mismatched runtime version, or one that assumes an API the shipped binary can't handle — and the
  fact that **old app versions live for a long time**, so contract changes must stay backward-compatible
  and a forced-update path must exist *before* it's needed. Plus rollout patterns matched to blast
  radius (staged percentages with **halt criteria defined up front, or it's theatre**), **feature flags
  as the fastest incident mitigation** (faster than a rollback, far faster than a store build),
  versioning and build numbers, release trains, a **hotfix path that includes merging the fix forward**
  (the step routinely skipped, which turns hotfixes into regressions), and rollback per surface —
  including that a store binary generally **cannot** be un-shipped, which is the real argument for
  staged rollout. Works for mobile, web, desktop, and APIs.

### Changed
- **`expo` substantially deepened** and made user-invocable. Adds **config plugins as the small-tweak
  mechanism** (and the guidance that most tweaks need no plugin — check the library's documented props
  first), **never hand-edit `ios/`/`android/` under CNG** (the change vanishes on the next prebuild —
  a top "worked locally, broke in CI" cause), **environments and app variants** (`EXPO_PUBLIC_*` is
  inlined into the bundle and therefore public — never a secret there; install dev/preview/prod side
  by side), **debugging** (clear Metro cache, native logs for launch crashes, and the single most
  common Expo confusion — **adding a native module then only reloading JS instead of rebuilding the
  dev client**), a **step-by-step SDK upgrade** (one major at a time; audit third-party native deps
  early; an SDK bump can never be an OTA), and a **common traps** list. Verification now requires
  testing an OTA **against a build of the currently released binary**, not the development build.
- **`work` routes the new gates** — readiness/checklist requests to `checklists`, release/rollout/
  rollback requests to `release-strategy`, with store mechanics still in `mobile-release` and deploy
  mechanics in `infra`.

## [0.18.0]

Rounds out the stacks this team actually ships on. **React Native, JS/TS frameworks, and .NET are the
primary focus**; everything else supports them. Adds the .NET half of full-stack work, the tooling that
keeps a frontend and backend agreeing on a contract, and the two ways an app gets installed.

### Added
- **`dotnet` skill — full-stack .NET, and a primary stack.** **Auto-applies whenever the work touches
  .NET** (`*.csproj`, `*.sln`, `Program.cs`, `appsettings.json`, `*.cs`). Detects `<TargetFramework>`
  first — the version changes the correct answer — and **distinguishes modern .NET from .NET Framework
  4.x**, which are different platforms. Covers ASP.NET Core (minimal APIs vs controllers, middleware
  order, `ProblemDetails`, **never exposing EF entities from an endpoint** and the over-posting bug it
  causes), **DI lifetimes and the captive-dependency bug** (a `Scoped` `DbContext` captured by a
  `Singleton` → cross-request data bleed), **EF Core** (the N+1, `AsNoTracking`, when `IQueryable`
  materializes, reviewing generated migrations, and why auto-migrate-on-startup is wrong in
  production), **async correctness** (no `.Result`/`.Wait()`, `async void`, cancellation tokens),
  Blazor Server vs WebAssembly (including "all shipped WASM code is public"), MAUI/WPF/WinUI,
  background services, xUnit + `WebApplicationFactory` — and a warning that **the EF in-memory
  provider is not a relational database** and gives false confidence. Includes a **pairing .NET with a
  JS frontend** section: the contract seam, JSON casing, `DateTimeOffset`, CORS, deploy order.
- **`api-tooling` skill** — the contract, tooled. Spec-first vs code-first, what makes a spec worth
  having (**documented error responses**, accurate nullability, named schemas, CI linting),
  Swagger UI in production as an exposure decision, **collections committed to the repo** with
  values in a git-ignored environment file (Bruno/`.http` diff cleanly; Postman's cloud workspace is
  invisible to review), **generating the frontend's client from the spec instead of hand-writing types
  twice**, mocking from the spec, and **contract testing** — with the specific failure it prevents:
  backend tests pass, frontend tests pass against mocks, and integration breaks in staging.
- **`desktop` skill** — Windows/macOS/Linux. **Asks whether it needs to be native at all** (a PWA
  skips signing, installers, and update infrastructure entirely), then an honest Electron vs Tauri vs
  MAUI vs WPF comparison with real costs. Covers the **security model** (context isolation on, node
  integration off, a narrow `contextBridge` API, IPC validated like an HTTP request — an XSS in a
  privileged renderer is code execution on the user's machine), native integration, local data,
  **auto-update planned before v1** (shipping v1 without it strands every user), **code signing and
  notarization** as the step that blocks releases, per-OS packaging, and a CI matrix per OS.
- **`pwa` skill** — installable, offline-capable web apps. Installability requirements and how to debug
  a refusal, the **service worker lifecycle** that causes nearly every confusing PWA bug (install →
  waiting → activate, `skipWaiting` swapping the SW under a running page, the first load never being
  controlled), caching strategy per resource type, **the worst failure mode — caching HTML or the SW
  indefinitely, producing an app that can never be updated remotely — and the kill switch that prevents
  it**, offline as a design problem rather than a flag, an update prompt that doesn't reload mid-task,
  push permission timing (a denial is effectively permanent), evictable storage, and iOS as the
  deciding constraint to verify via `learn` rather than assume.

### Changed
- **`work` routes the new stacks**, with .NET and the JS/TS frameworks as primary: `dotnet` and
  `python` auto-apply on detection, API contract work goes to `api-tooling`, and installable-app
  requests go to `desktop` or `pwa` — asking which is warranted rather than defaulting to the heavier
  one.

## [0.17.0]

Shipkit stops being frontend-only. This release adds the server side, the data layer, the machines it
runs on, Python, and UI/UX design — so a folder holding a UI **and** a backend is fully covered by one
toolkit, with each sub-project routed to the skills that actually fit it.

### Added
- **`backend` skill** — the server side. API contracts (REST/GraphQL/gRPC and when each is right),
  **authentication vs authorization** (including the IDOR/BOLA ownership check that is the most common
  real-world API breach), boundary validation, **resilience** (timeouts on every outbound call, retries
  with backoff + jitter, circuit breakers, graceful degradation, no silent failures), caching as a
  correctness decision, async work and queues, service boundaries (modular-monolith-first), and
  observability. Includes a **"working across UI and backend"** section for tracing a request end-to-end
  when the folder holds sibling repos — most FE/BE bugs are contract drift, not logic.
- **`database` skill** — the data layer, SQL and NoSQL. Choosing the store **from the access pattern**
  (Postgres until measurement says otherwise), modeling and constraints, **indexing for the real query**
  (leftmost-prefix, covering, partial, and the unindexed-FK trap), diagnosing a slow query with
  `EXPLAIN ANALYZE` (and recognizing the N+1 that is an *app* fix), transactions/locking/deadlocks,
  **expand→migrate→contract migrations** that don't break a running app, connection pooling (the
  serverless-connection-storm), and backup/replica reality.
- **`infra` skill** — running it somewhere reliably. Environment parity (build once, promote the same
  artifact), **networking diagnosed in layers** (DNS → port/firewall → TLS chain → proxy → the
  bind-to-`0.0.0.0` trap → CORS), availability right-sized to what downtime actually costs,
  liveness vs readiness, deploy strategies and rollback, config and secrets, monitoring the boring
  killers — and a **cross-OS section (Linux/macOS/Windows)** covering the bugs that only appear on one
  platform: case-sensitivity breaking Linux CI, CRLF, arch mismatch, path and tooling differences.
- **`python` skill** — **auto-applies whenever the work touches Python** (`*.py`, `pyproject.toml`,
  `requirements.txt`, `manage.py`, …), no need to ask. Environments and the repo's existing dependency
  tool (match, don't migrate), `src/` layout, typing and ruff/mypy, **the traps that actually bite**
  (mutable defaults, late binding, bare `except`, floats for money, naive datetimes, f-strings in
  logging), **concurrency chosen against the GIL**, and pytest practice.
- **`ui-ux` skill** — design method, not decoration. **Detects the existing design system first** (the
  strongest decision is the one already made), the four-question thinking process before any pixel,
  hierarchy as the core skill, **color as a system with reasons** (neutrals do the work, ramps not
  values, AA contrast as correctness, never color-alone meaning, dark mode designed not inverted), the
  **states that get skipped and become bugs** (empty/loading/error/no-permission), forms, responsive,
  motion, and a **ruthless simplification pass** (remove → defer → group → unify → rewrite → *then*
  restyle).
- **`ARCHITECTURE.md` generation** in `scaffold-workspace`, from a new template — the pieces, a text
  diagram of the real request path, **one representative request traced end-to-end with `file:line`
  proof**, data stores, boundary rules with a *why*, and an honest known-limits section. Written at the
  **workspace root** for a multi-project folder so a UI and its backend share one architecture doc
  instead of two that drift. Skipped (with a reason) when a small app has no architecture to describe —
  the scaffolder previously git-ignored this file without ever generating it.

### Changed
- **`reviewer` agent now reports by severity and checks the docs.** Reviews **changed files only**
  (optionally scoped to a sub-path like one app in a multi-project folder), classifies every finding as
  **Critical / Warning / Suggestion** with a required `file:line` **and a concrete failure scenario** —
  a finding with no failure scenario is a Suggestion, and ties go to Warning, so severity can't be
  inflated. Adds a **documentation review** that auto-detects the repo's real docs (ARCHITECTURE, READMEs,
  CONTRIBUTING, anything `CLAUDE.md` points at; an explicit list overrides) and marks each
  Required/Not Required **only** for a change in behavior, architecture, configuration, security, or
  dev workflow. Stays read-only: the caller shows the report, gets a yes, **fixes Critical + Warning
  only**, leaves Suggestions alone, and re-runs the review to confirm.
- **`ENGINEERING.md` gained two always-loaded rules** (both above `END CORE`, so every skill inherits
  them at no extra cost):
  - **Comment standard** — 1–2 lines maximum, plain English, **why not what**. No narrating the change,
    no stale comments, one-line docstrings on public functions that don't restate the signature.
  - **Verify your own work, automatically** — after any code change, run the project's **existing**
    tests/lint/typecheck/build without being asked, narrowest scope first, and report the real outcome.
    A failing check is not done; an unrun check is marked `unverified`, never implied as a pass.
- **`work` routing is no longer frontend-only.** Routes the server side by layer (`backend`,
  `database`, `infra`, `python`, `ui-ux`), and **routes each sub-project by its own stack** — a Python
  service in a folder with a Next app is still a Python service. A non-JS repo no longer gets "shipkit
  won't apply"; only the frontend stack skills sit out. Requests spanning the UI/backend seam are worked
  on both sides in one pass. Review requests route to the `reviewer` flow above.
- **`code/REPOS.md` template widened** beyond the frontend — a **Projects in this workspace** table
  (type, stack, own git, start command) plus a service section (routes, domain, data access, migrations,
  tests) when a backend is detected.

## [0.16.0]

### Added
- **`okrs` skill** — outcome-driven engineering goals for leads. Drafts, reviews, tracks, and scores
  OKRs, enforcing the core rule that **a Key Result measures a change in the world, not a task done**
  (rewrites "migrate to Kubernetes" → "support 3× traffic with no downtime"), the **70/30**
  business-vs-excellence split, the 2–4 objectives / 2–5 KRs limits, a baseline→target on every KR,
  and a first-class tech-debt objective. **Cascades** company → dept → team → individual, **tracks
  weekly against real git/PR/CI/DORA data** (deployment frequency, lead time, MTTR, change-failure —
  reusing the reads `meetings` already does; names external-tool metrics to read rather than inventing
  them), and facilitates honest **0.0–1.0 quarter-end scoring + retro**. Routed from `work`; pairs with
  `perspectives` (eng-lead lens), `meetings`, `retro`.

## [0.15.0]

### Changed
- **`performance` gained a diagnostic loop** — it now leads with *define target + baseline → reproduce
  on realistic conditions (throttled, low-end device, prod build, real data) → profile to localize the
  ACTUAL bottleneck → fix the biggest thing → re-measure vs baseline → explain it*, instead of jumping
  to a fix menu. Added an **explain-the-fix** output (what it was · what changed · before→after ·
  tradeoff) so the team learns, and made it user-invocable.
- **`debug` gained regression hunting + deep-runtime diagnosis.** "It was fine before" → pin the
  last-good state, diff good→bad, and **`git bisect run`** to the exact culprit commit, then root-cause
  it (not just revert). New deep-runtime section for **races, memory leaks (heap snapshots), flaky
  behavior, and native crashes (symbolicated logcat/crash reports)** — runtime evidence, not just code
  reading. Close-out now **explains the root cause + fix + how to avoid the class** in plain words, not
  only in the postmortem file.
- **`PITCH.md`** added — an internal pitch kit with grouped, ready-to-send pitches (headline, short
  teaser, full mixed-team, dev-focused, lead/manager), led by the idea→market orchestrator. Linked
  from the README; carries placeholders each sharer fills. Docs only — no version bump.

## [0.14.0]

### Added
- **`product` skill — the orchestrator.** Turns a raw idea into a market-ready product by driving the
  whole journey in **gated phases** — validate (Phase 0, `product-reviewer` + PM lens) → define (PRD,
  ruthless MVP) → design (`architecture` + `integrations`/`compliance`/`i18n`/`state-data`) → plan
  (backlog, roadmap, test & launch plans, risks across all roles) → build MVP (`start-story`) → launch
  (`mobile-release`/`ci-cd`) → **close the feedback loop** (gather→triage→feed back to the roadmap).
  Each phase ends in a **go/no-go gate**; a hard rule forbids building before the plan is approved.
  Conducts the existing skills + every role lens (`perspectives`) rather than re-implementing them.
  Generates a living doc set (`PRODUCT-PLAN`, `PRD`, `FEEDBACK-LOOP`, plus ADR/roadmap/test/launch on
  demand) under `docs/product/`, and can render a shareable one-pager via `Artifact`. Routed from
  `work` for "I have an idea…" / "turn this into a product" / "take it to market".

## [0.13.0]

### Added
- **`integrations` skill** — a safe, consistent method for wiring any third-party SDK (Firebase,
  Supabase, Sentry, Datadog, Braze, analytics/push/auth/payments/flags): public-vs-secret keys,
  init-once, **isolate failures so an observability SDK never crashes the app**, consent/privacy,
  region pinning, native-rebuild awareness. Fetches each vendor's current, version-matched setup via
  `learn` — never from memory.
- **`compliance` skill** — regulated-domain engineering (healthcare/finance): audit logging (log the
  event, never the sensitive value), reconciliation (detect silent divergence), access control, data
  residency, retention, and evidence for certification (SOC 2/HITRUST/ISO). Gap-checks the codebase,
  fetches the specific regulation (HIPAA/GDPR/PCI) via `learn`. **Advises on engineering gaps; never
  certifies** — that's for auditors/legal.
- **`i18n` skill** — internationalization (externalize strings, ICU plurals, RTL-from-the-start,
  `Intl` date/number/currency formatting, detection + fallback) **and** region-aware behavior (data
  residency, per-region rollout/legal/consent — distinct from locale). Detects the installed i18n lib.

### Changed
- **`mobile-release` extended** beyond phone stores: **pre-registration / pre-order & launch-day**
  coordination, and **TV (tvOS/Android TV), desktop (Electron/Tauri/Mac Catalyst), and kiosk
  (MDM/managed)** release targets — each with its own store/deployment path (fetch current rules via
  `learn`).
- `work` routes the new domains; `learn` defers SDK-wiring / compliance / i18n to their owners.

## [0.12.0]

### Added
- **SessionStart nudge — shipkit announces itself in a fresh session** without typing
  `/shipkit:work`. A new `SessionStart` hook (matchers `startup|resume`) prints a one-line reminder
  that the toolkit is available and whether the repo is scaffolded, then gets out of the way. It is
  **silent on non-frontend folders** (no `package.json` in the dir or a child → says nothing), so it
  never hijacks a backend/docs/unrelated chat. Full work-mode stays **opt-in** (type the command or
  describe a task) — the hook nudges, it doesn't force-load context every session.
  - *Cross-session memory is unchanged and already works:* the scaffolded `CLAUDE.md` is auto-read by
    Claude Code at the start of every session, and Step 5 wrap-up + `investigations/` carry "where we
    left off" forward — so tomorrow's session inherits today's context with no command.

## [0.11.0]

### Added
- **Root-level workspace docs for multi-project folders.** `scaffold-workspace` now resolves the
  workspace **root** before writing: a single project or a monorepo gets docs at its own root (as
  before), but a folder holding **several separate projects** (e.g. `web/` + `api/` + `mobile/`, each
  its own repo) is treated as a **workspace root** — the shared `CLAUDE.md`, `investigations/`, and
  `code/REPOS.md` are written at the **root so they span every sub-project**, not buried inside one.
  Per-project `CLAUDE.md` only when a sub-repo has heavy project-specific rules. Asks when the layout
  is ambiguous.
- `work` now checks the **workspace root** (`../CLAUDE.md`, `../code/REPOS.md`) too when deciding
  whether docs already exist, so a session started inside a sub-repo finds the shared docs instead of
  re-offering to scaffold. Step 5 wrap-up writes cross-repo work-log entries to the **root**
  `investigations/` (noting which sub-project(s) they touched) — one shared memory for the workspace.

## [0.10.0]

### Added
- **Multi-repo & full-stack awareness.** `work` now scans the folder for sibling repos
  (`frontend/` + `backend/`, each maybe its own `.git`, any language) and monorepo apps
  (`apps/*`, `packages/*`), names them in the orientation, and **asks which app/layer** a bug/feature
  is in instead of guessing the first one found.
- **`debug` traces the full stack, not just the frontend.** A frontend symptom is followed across the
  boundary — UI → network → API handler → service → DB query → the data — into the sibling **backend**
  repo when the cause lives there (reading BE code is always allowed). New Step 1.5 pins the right
  repo/layer first (asks if ambiguous).
- **Database safety — READ-ONLY by default.** New rule in `debug`: `SELECT`/`EXPLAIN`/schema/migration
  *reads* need no ask; any write (`INSERT`/`UPDATE`/`DELETE`/`DROP`/`ALTER`/`TRUNCATE`/migrations/seeds)
  requires an **explicit user go-ahead** — never run a destructive query to reproduce or "test a fix",
  never touch production data without specific confirmation, prefer a replica/dev DB, and treat
  connection strings as secrets (keys not values, per `GIT.md`).

### Fixed
- `debug` frontmatter had a mid-description `:` that broke its YAML (would have silently dropped all
  metadata at runtime, disabling auto-trigger). Rephrased; strict validation passes.

## [0.9.1]

### Changed
- `work` **first-run discoverability** — after orientation, a first-time user (or an evaluating lead)
  now sees a one-line capability nudge grouping what they can ask for in plain outcomes (build · fix ·
  ship · run · design · standup), instead of a blank "say what you need" invite. Shows only on the
  first turn / on a greeting — never nags regulars.
- `work` **greeting & "what can you do?" handling** — these now return a grouped plain-English tour of
  the capabilities instead of falling through to specialist-matching (which left newcomers guessing).
- `work` **non-frontend repos** — no `package.json` no longer assumes "new React app". Distinguishes a
  truly empty dir (offer `create-project`) from a real backend/docs/other repo (say so honestly; the
  stack skills bow out, the general ones — `architecture`/`meetings`/`learn`/`perspectives` — still
  apply). Stops pushing `create-project` on repos it doesn't fit.

## [0.9.0]

### Added
- `architecture` skill — system & product design, **right-sized to the stage** (startup MVP →
  mid-market → enterprise/regulated) and delivery model (SaaS multi-tenant, white-label, PaaS/IaaS).
  Carries the durable method — the scaling ladder (measure → cache → replicas → queue → shard →
  decompose), back-of-envelope capacity math, tenancy/isolation models, tradeoff framing — and
  **fetches live specs via `learn`** (payment rails like UPI/ONDC, cloud limits, compliance). Names
  the pattern behind "build something like WhatsApp/Uber/Amazon/Shopify" instead of reciting a stale
  diagram, actively calls out over-engineering, and ends every consequential call in an **ADR**.
  Routed from `work`; `learn` now defers system-design topics to it.

## [0.8.0]

### Added
- `meetings` skill — drafts agile-ceremony updates from the user's **real work** (uncommitted
  working changes + recent commits + GitHub PRs): `standup`, `weekly`, `demo`/show-up prep, and a
  *team* sprint `retro`. Also handles ad-hoc "what did I do today / yesterday / on `<date>`" by
  parsing the phrase into a git `--since`/`--until` window (resolved against the real current date).
  User-invocable **and** auto-triggering via description phrases. Evidence-only: never fabricates
  progress, asks the human for blockers, degrades to git-only when `gh` is absent. Prints
  ready-to-paste plain-English markdown; no file writes by default. Distinct from the code-`retro`
  skill (which promotes lessons into `CLAUDE.md`).

## [0.7.5]

### Added
- `work` **Step 5 — Wrap up**: at session end (or on request), distill the session into the repo's
  durable memory — update CLAUDE.md **Project context** (goal/next/decisions) and append
  `investigations/` — so the next session starts oriented instead of relying on lost chat history.
  This is the file-based form of hierarchical summarization (project + session layers). Advisory, no
  secret values.

## [0.7.4]

### Added
- CLAUDE.md template gains a **Project context** section (who it's for, goal now, key decisions,
  constraints, next/open) — orientation the code/git can't hold. `scaffold-workspace` fills it by
  asking the user (Step 2.4); leaves placeholders rather than inventing, never stores secret values.

## [0.7.3]

### Changed
- STYLE.md: prefer structured output (bullets/table/labeled fields) over prose when it fits.

## [0.7.2]

### Changed
- STYLE.md: explicit token-economy rule — minimum tokens for the job, cut filler/repetition, don't
  restate the request or quote tool output unless it changes the answer, max information density.

## [0.7.1]

### Changed
- `work` now explicitly **stays resident for the whole session** — after loading, it keeps
  auto-routing each plain-English request to the right specialist turn after turn (the user never
  types a skill name and never re-invokes `work`), and never announces which skill it used. Clarifies
  that `/shipkit:work` is a mode, not a one-shot command.

## [0.7.0]

### Added
- **`/shipkit:perspectives`** — answer through a role lens (Staff/Principal eng, software
  architect/consultant, PM/PO, eng/team lead, CTO/CEO/COO/CFO). Ships each role's *questions and
  priorities* as reasoning lenses (not stale encyclopedic content); fetches facts a lens needs via
  `learn`.
- **`/shipkit:company`** — a company-level project registry in one user-owned file (each repo's
  stack, defaults, conventions, knowledge-source links) so `work` is aware of all the company's
  projects, not just the current repo. Keys/links only, never secret values.

### Changed
- **Secrets handling (GIT.md):** explicit keys-yes / values-never rule — you may read and learn env
  var *names* to understand what a project needs, but never absorb, repeat, log, or write the
  *values*; mask them (`KEY=••••••`) and let the user supply/inject them.
- **Existing-vs-new code (ENGINEERING.md):** in an existing codebase, match its style/patterns; suggest
  a more scalable approach only when asked (or a one-line optional aside). For a new project, default to
  the highly scalable, clean approach. Review your own diff against the standards + verify it works
  before calling done.

## [0.6.0]

### Added
- **`/shipkit:docker`** — containerize a frontend/mobile app: Dockerfiles for Node/Next/Vite,
  multi-stage builds, layer caching, `.dockerignore`, docker-compose for local dev + a DB, dev
  containers, image-size tips. Scoped to the app in front of you; broader infra (K8s/Terraform/cloud)
  routes to `learn`. Notes the iOS-can't-containerize caveat for mobile.

## [0.5.1]

### Changed
- Added a **code-comment standard** to `ENGINEERING.md`: comment the *why* (intent, constraint,
  gotcha), never narrate the *what* or write changelog-style comments (`// added X`, `// fixed`);
  prefer self-documenting code; match the file's existing comment style. Every code-writing skill
  (implementer, debug, tester) inherits it.

## [0.5.0]

### Added
- **`/shipkit:learn`** — on-demand knowledge fetcher for topics no dedicated skill covers
  (backend/API, security/OWASP, CI-CD, Postman, architecture, cloud/infra, more). Grounds answers in
  real sources, applies them, optionally saves a note. Gives the toolkit open-ended breadth at the
  cost of one skill's description rather than a heavy always-loaded skill per subject.

### Changed
- **Token reduction:** compressed all 22 skill + 7 agent descriptions to one tight line each
  (routing/trigger signal preserved), and compressed the `work` body ~45% (added an `END CORE`
  marker after its always-needed steps, routing map below). Per-turn description cost and per-load
  `work` cost both cut, quality unchanged.

### Notes
- Documented a platform constraint (in `self-check`): for **plugin** skills there's no way to hide a
  description from context while keeping it routable — `disable-model-invocation: true` also blocks
  Skill-tool routing, and `skillOverrides` doesn't apply to plugin skills. So description tokens are a
  fixed cost of routable skills; the only levers are fewer skills or shorter descriptions.

## [0.4.1]

### Changed
- `work` now **proactively offers to scaffold** right after orientation (Step 2.5): a one-line "why"
  plus the choice (durable docs / session-only lite / skip), gated on the user's acceptance — instead
  of sitting idle until asked. Skips the offer when good workspace docs already exist.

## [0.4.0]

### Changed
- **Single entry point in the menu.** Only `/shipkit:work` shows in the `/shipkit:` menu; the other
  20 skills are now `user-invocable: false` — hidden from the manual menu but still auto-triggered by
  description and routed through `work`. No more scrolling past 21 commands.
- **`work` infers intent and routes silently.** Strengthened so it maps plain-English requests to the
  right specialist without naming skills; when genuinely ambiguous it offers plain outcome-based
  options (e.g. "fix a bug / add something / check it's production-ready"), never a dump of skill names.
- **`work` stays conversational** — an ongoing session (say what you need, turn after turn), not a
  one-shot dispatch.
- **In-context "lite" mode** — `work` can hold a repo's detected conventions in-session instead of
  writing `CLAUDE.md` files, for users who want zero repo footprint (session-only, re-detected next time).

## [0.3.0]

### Added
- **`/shipkit:testing`** — test-pyramid reference: what to test at which level, RTL/Vitest/Jest,
  Playwright + Detox/Maestro E2E, mocking at the boundary, meaningful coverage.
- **`/shipkit:performance`** — Core Web Vitals, bundle analysis/code-splitting, render perf, and
  React Native startup/list/animation perf. Measure-first.
- **`/shipkit:state-data`** — server-vs-client state split, TanStack Query/SWR, Zustand/Redux
  Toolkit/Context, React Hook Form + Zod, and when to reach for which.
- **`/shipkit:self-check`** — audits the plugin itself for drift (version mismatch, stale
  descriptions, broken cross-refs, missing CHANGELOG, validation errors).
- **Version-sync hook** — `PostToolUse` guard warns when `plugin.json` / `marketplace.json` versions
  disagree or a version ships without a matching CHANGELOG entry.
- **CHANGELOG.md** (this file).

### Fixed
- Synced `marketplace.json` (version + description + keywords) with `plugin.json`, which had drifted.

## [0.2.0]

### Added
- **`/shipkit:debug`** — root-cause a broken app via the OODA loop (reproduce → root-cause → fix →
  verify), checking `investigations/` for past occurrences first.
- **`/shipkit:retro`** — mine `investigations/` + git history for recurring patterns and propose
  targeted `CLAUDE.md` convention updates (advisory).
- **`/shipkit:deps`** — safe dependency upgrades: batch minor/patch, read the changelog before majors.
- **`/shipkit:open-pr`** — compose a PR body from the review/security/a11y/test verdicts and open it
  via `gh` (GitHub) or `az` (Azure DevOps).
- **`/shipkit:a11y`** reference skill + **`a11y-reviewer`** agent — WCAG/keyboard/screen-reader for
  web + React Native.
- Cross-OS environment detection in `get-it-running` (Windows Git Bash / macOS / Linux) with a
  managed-install-first strategy (brew/winget/choco/apt auto-register PATH).
- Plain-English user-output rule in `STYLE.md` (dense on disk, simple on screen).

### Changed
- **Token efficiency:** contracts split into always-loaded *core* + read-on-demand *reference*
  (`END CORE` marker); `work` loads only the cores. Contract load ~6.1K → ~3.7K tokens.
- Compressed contract + skill prose ~20–30% with no behavior change; trimmed always-on skill
  description trigger-lists.
- **Model tiers by job weight:** `planner` / `implementer` / `security-reviewer` on opus (deep
  reasoning); `reviewer` / `tester` / `product-reviewer` / `a11y-reviewer` on sonnet (mechanical).
- `work` router now hides plugin-internal reads and surfaces reads of the user's own files.

## [0.1.0]

### Added
- Initial release: `create-project`, `get-it-running`, `scaffold-workspace`, `start-story`;
  reference skills (`react-web`, `nextjs`, `react-native`, `expo`, `mobile-release`, `git-github`,
  `ci-cd`); role agents (`planner`, `implementer`, `reviewer`, `tester`, `product-reviewer`,
  `security-reviewer`); the `work` entry point; four shared contracts; guardrail hooks.

[Keep a Changelog]: https://keepachangelog.com/en/1.1.0/
