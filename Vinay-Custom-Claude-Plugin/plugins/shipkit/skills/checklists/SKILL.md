---
name: checklists
description: Run a real quality gate against this repo — dev check (is my machine and branch healthy), pre-merge (is this change safe to merge), pre-release (is this build safe to ship), and post-release (did it actually land well). Executes the project's own build, tests, lint, type check, and audits rather than asking, reports PASS/FAIL/NEEDS-INPUT per item with the real output, and blocks a gate on any failure. Use for "run the dev check", "is this ready to merge", "production readiness", "pre-release checklist", "are we good to ship", "post-release check". Detects the stack and version first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Checklists (gates that actually run)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (verify your own work; a failing check is not done) and
`${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, never imply a pass you didn't run). Per
`${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`, **detect the stack and installed versions first** and check
what *this* project actually has — not a generic list.

Per `${CLAUDE_PLUGIN_ROOT}/RUNTIME.md`: gate commands are **local and read-only by default**. Build,
test, lint, and audit run in-tool (they're finite — report the verdict, paste only the failing line).
But a gate never deploys, migrates, or touches a shared environment to "check" something — if an item
genuinely needs that, mark it **NEEDS-INPUT** and ask. A long build whose logs matter goes to a
visible terminal or a log file you name.

## The rule that makes this useful
**Run the check; don't ask the user whether it passes.** A checklist that asks "are your tests
passing?" is a form. This skill executes the repo's own commands and reports the real output. An item
that can't be run is marked **NEEDS-INPUT** with the reason — never assumed green.

## Step 0 — Detect the project and its commands
Find the real commands before running anything; never invent one.

| Source | What to read |
|---|---|
| `package.json` → `scripts` | `build`, `test`, `lint`, `typecheck`, `e2e` — the team's actual names |
| `pyproject.toml` / `Makefile` / `tox.ini` | Python entry points → `python` |
| `*.csproj` / `*.sln` | `dotnet build` / `dotnet test` → `dotnet` |
| `.github/workflows/*.yml` | **The best source** — CI already encodes the real gate. Mirror it |
| `app.json` / `eas.json` | Expo/EAS profiles → `expo`, `release-strategy` |
| `docker-compose.yml`, IaC | Runtime shape → `infra` |
| `.env.example` | Required config **names** (never values) |

**Multi-project folder** (a UI plus a backend): ask which project the gate is for, or run per project
and report separately. Don't run a JS gate against a .NET service.

**Pick the gate** from the request; if unclear, ask which of the four. Run only that gate's items.

## Gate 1 — Dev check ("is my setup and branch healthy?")
Fast, local, safe. Run this when something feels off or before starting work.

| # | Check | How |
|---|---|---|
| 1 | Toolchain versions match the project | `.nvmrc`/`engines`/`global.json`/`.python-version` vs what's installed |
| 2 | Dependencies installed and lockfile clean | install status; `git status` shows no unexpected lockfile churn |
| 3 | Required env var **names** present | compare `.env.example` keys against the local env — report missing **names**, never values |
| 4 | App builds | the repo's build command |
| 5 | Type check passes | `tsc --noEmit` / `mypy` / `dotnet build` warnings |
| 6 | Lint passes | the repo's linter |
| 7 | Unit tests pass | the repo's test command |
| 8 | App actually starts | dev server / `dotnet run` / Metro — confirm it serves, then stop it |
| 9 | Branch is current | behind/ahead of the base branch; unmerged conflicts |

Failing 1–3 → `get-it-running`. Failing 8 on mobile → `expo`/`react-native`.

## Gate 2 — Pre-merge ("is this change safe to merge?")
Scoped to **the diff**, not the whole repo. Pairs with the `reviewer` agent.

| # | Check | How |
|---|---|---|
| 1 | Everything in Gate 1 still green | re-run build/type/lint/test |
| 2 | Tests cover the changed behavior | new/changed logic has a test; run the affected suite |
| 3 | Code review done | `reviewer` — **no unresolved Critical or Warning** |
| 4 | Security review, if it touches auth/input/secrets/data | `security-reviewer` |
| 5 | A11y review, if it touches UI | `a11y-reviewer` (+ `ui-ux` for states/hierarchy) |
| 6 | **No secrets in the diff** | scan the diff for keys/tokens/connection strings — a hit **blocks** (`GIT.md`) |
| 7 | No debug leftovers | stray `console.log`, `debugger`, commented-out blocks, `.only` in tests |
| 8 | Migrations are safe | expand→migrate→contract, reversible, not auto-run at startup (`database`) |
| 9 | Contract changes are additive or versioned | removed/renamed/narrowed fields need a version + deprecation (`api-tooling`) |
| 10 | Config/env changes documented | new var **names** in `.env.example` and the docs |
| 11 | Docs updated where required | per `reviewer`'s documentation review |
| 12 | Commit messages follow the repo convention | `git log` style, ticket ref, **no AI trailers** (`GIT.md`) |

## Gate 3 — Pre-release ("is this build safe to ship?")
The expensive gate. Run against a **release build**, not a dev build — they behave differently.

**Correctness & quality**
| # | Check |
|---|---|
| 1 | Gate 2 fully green on the release commit |
| 2 | Full test suite passes, including E2E |
| 3 | **Release/production build succeeds** (minified, optimized — not the dev build) |
| 4 | Smoke-test the critical user flows on the real artifact |
| 5 | Tested on real targets: lowest supported browser/OS/device, not just the dev machine |

**Security & compliance**
| # | Check |
|---|---|
| 6 | Dependency audit — no known high/critical vulnerabilities (`deps`) |
| 7 | No secrets in the bundle/image; **client bundles are public** (`GIT.md`, `infra`) |
| 8 | Auth and per-resource authorization verified on changed endpoints (`backend`) |
| 9 | Debug/verbose logging off; source maps handled deliberately |
| 10 | Regulated domains: audit logging, retention, residency (`compliance`) |

**Operability**
| # | Check |
|---|---|
| 11 | Config present for the target environment (names verified, values supplied by the team) |
| 12 | Migrations tested forward **and** rolled back on a copy (`database`) |
| 13 | Monitoring + alerting cover the new surface; error tracking receives events (`infra`) |
| 14 | Health checks correct — liveness vs readiness (`infra`) |
| 15 | **Rollback plan written and actually tested** (`release-strategy`) |
| 16 | Performance measured against baseline — no regression (`performance`) |
| 17 | Version bumped; changelog/release notes written (`release-strategy`) |

**Platform-specific** (only what applies)
| Target | Extra |
|---|---|
| **Mobile** | Store metadata, privacy declarations, signing credentials valid, **OTA-vs-rebuild decision correct** (`expo`), staged rollout configured (`mobile-release`) |
| **Web** | Caching headers correct; **service worker won't strand users** (`pwa`); CDN invalidation planned |
| **Desktop** | Artifacts signed/notarized, installer tested clean, auto-update path verified (`desktop`) |
| **API** | Spec matches the code; breaking changes versioned (`api-tooling`) |

## Gate 4 — Post-release ("did it land well?")
Runs *after* shipping — the gate teams skip and then discover problems from users.

| # | Check | Window |
|---|---|---|
| 1 | Error rate vs the pre-release baseline | first 30–60 min, then 24h |
| 2 | Latency p95/p99 not degraded | same |
| 3 | Crash-free rate (mobile/desktop) | 24h — a store rollout can be halted |
| 4 | Key business flows still converting | 24h |
| 5 | Logs show no new recurring error signature | first hours |
| 6 | Rollout progressing or halted deliberately (`release-strategy`) | per stage |
| 7 | Update adoption climbing (OTA/auto-update) | 24–72h |
| 8 | Alerts quiet, or each firing one is explained | ongoing |
| 9 | Rollback still available if this is a staged rollout | until 100% |

**Anything red → stop the rollout first, investigate second** (`ENGINEERING.md`: mitigate before
forensics). Then a work-log entry in `investigations/`.

## Output — exactly this shape

```text
Gate: <dev | pre-merge | pre-release | post-release>
Project: <name/path> · Stack: <detected + versions>

PASS      3  ·  FAIL  2  ·  NEEDS-INPUT  1  ·  N/A  4

FAIL
1. <item> → <the command run> → <the real error line> → <the fix>
2. ...

NEEDS-INPUT
1. <item> → why it couldn't be verified → what you need

PASS (summary)
- <item> · <item> · <item>

N/A
- <item> — <why it doesn't apply here>

Verdict: BLOCKED (2 failures) | READY | READY WITH RISKS: <the risks>
```

Rules: **any FAIL blocks the gate.** Never report PASS for something you didn't run — that's
NEEDS-INPUT. Mark items genuinely inapplicable as N/A with a reason rather than padding the pass count.

## Guardrails
- **Run the repo's own commands**; never invent one or a generic "npm test" that isn't there.
- **Ask before anything slow, costly, or shared** — full E2E, a cloud build, anything touching staging
  or production. Say what you'd run and wait.
- **Never run a destructive or production-mutating command** as part of a check.
- **Read-only against live systems.** Verifying a migration means testing it on a copy (`database`).
- **Never print a secret value** — report a missing key by **name** (`GIT.md`). A secret found in the
  diff or bundle is an immediate FAIL, reported without quoting it.
- **Detect versions before version-specific checks** (`VERSIONING.md`); if the project is outside a
  skill's baseline, fetch that version's requirements via `learn` — store and platform rules
  especially change often.
- **Don't pad the list.** Items that don't apply are N/A, not silent passes.
- Record a non-trivial gate run (especially a failed release gate) in `investigations/` (`STYLE.md`).
