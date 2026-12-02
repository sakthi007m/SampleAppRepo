---
name: release-strategy
description: Decide HOW to ship a change and how to undo it — OTA update vs a store build, staged and phased rollout percentages, canary and blue-green, feature flags to separate deploy from release, versioning schemes and runtime compatibility, release cadence and trains, hotfix paths, and a rollback plan that has actually been tested. Works for mobile, web, desktop, and APIs. Use for "how should we release this", "OTA or a new build", "staged rollout", "we need to roll back", "release plan", "hotfix process", "what version number". Detects the delivery mechanism the project already uses.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Release strategy (how to ship, and how to undo it)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (blast radius, tradeoffs, **mitigate before forensics**)
and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English). This skill carries the **durable
method** — the decision and the safety net. **Store mechanics** (console steps, review, tracks) →
`mobile-release`; **deploy mechanics** (blue-green, health checks, infrastructure) → `infra`; **the
gate that says it's ready** → `checklists`; **Expo/EAS specifics** → `expo`. For current store rules
and platform limits, route to `learn` — they change often. **Method here; current facts via `learn`.**

## Step 0 — Detect the delivery mechanism
| Signal | Mechanism |
|---|---|
| `eas.json`, `expo-updates`, `runtimeVersion` | **Expo/EAS** — OTA available → `expo` |
| `react-native` without expo-updates | Store builds only, unless CodePush-equivalent is wired |
| `vercel.json`/`netlify.toml`/`fly.toml`, a CI deploy job | **Web deploy** → `infra` |
| Service worker present | **PWA update flow** → `pwa` (updates need a client-side prompt) |
| `electron-updater`/Tauri updater | **Desktop auto-update** → `desktop` |
| Flag SDK (LaunchDarkly, Unleash, Firebase Remote Config, a config table) | **Feature flags available** |
| `.github/workflows` release job | The existing pipeline → `ci-cd` |

Also detect **what's actually changing** — a copy tweak, a JS-only fix, a native dependency, a schema
change, an API contract change. That single fact drives most of the decision below.

## The decision — four questions, in order
Answer these before proposing a plan. Most releases are decided by 1 and 2 alone.

1. **What changed?** JS/asset only, native/binary, schema, or contract? → sets *what mechanism is even
   possible*.
2. **What's the blast radius if it's wrong?** Cosmetic, degraded, broken flow, or data loss? → sets
   *how gradually* to roll out.
3. **How fast can we detect a problem?** Do you have error rate, crash-free rate, and business-metric
   alerting on this surface? → **you cannot run a staged rollout you can't measure.** No monitoring
   means fix that first (`infra`).
4. **How do we undo it, and has that been tested?** → the rollback plan. **No tested rollback means
   don't ship yet**, or ship behind a flag.

## Mobile — OTA vs a store build
The most consequential mobile call, and the one most often got wrong.

**OTA (EAS Update / equivalent) is possible only for JS and asset changes** within the same
**runtime version**. It is **not** possible for: a new/updated native module, a change to app config
that affects the native project, a permissions change, a target-SDK bump, an app icon/name change, or
anything requiring a rebuild.

| Change | Ship via | Why |
|---|---|---|
| Copy, styling, JS logic, images | **OTA** | Minutes, no review, instant rollback by republishing |
| New native dependency / native config | **Store build** | The native binary changed — OTA can't carry it |
| Permissions, target SDK, app identity | **Store build** | Requires review and a new binary |
| Urgent JS fix in production | **OTA**, then fold into the next build | Fastest safe path |
| Schema-coupled change | **Store build + backward-compatible API first** | Old clients stay live for weeks (see below) |

**The trap:** shipping an OTA that assumes an API shape the older binary can't handle — or worse,
publishing an OTA to a runtime version that doesn't match, which either doesn't apply or crashes on
launch. **Verify the runtime version and test the OTA on a build of the currently-released binary**
before publishing (`expo`).

**Old app versions live for a long time.** Users update slowly; some never do. Every API change must
stay backward-compatible for as long as you support those binaries, and you need a **forced-update
mechanism** (a minimum-version check the app honors) for the case where you truly cannot support an
old client. Build that before you need it.

## Rollout patterns — match the pattern to the blast radius
| Pattern | Use when | Cost / caveat |
|---|---|---|
| **All at once** | Low risk, small user base, easy rollback (most web deploys) | Everyone gets the bug simultaneously |
| **Staged / phased rollout** | Mobile store releases, anything user-visible at scale | Slow (days); **you must watch the metrics or it's theatre** |
| **Canary** | Services where a small traffic slice can be compared directly | Needs traffic splitting + per-version metrics |
| **Blue-green** | Services needing instant switch and instant rollback | Double resources during the switch (`infra`) |
| **Feature flag** | Anything risky, or where release must be decoupled from deploy | Flag debt if not cleaned up |
| **Ring / internal-first** | Internal users → beta → everyone | Needs a tester cohort (TestFlight/closed track) |

**Staged rollout percentages** — a workable default for a consequential mobile release: start ~1–5%,
hold long enough to see a full daily cycle, then ~10% → 25% → 50% → 100%, halting on any regression.
**Halt criteria must be defined before you start** (e.g. "crash-free below X%, or error rate above
baseline"), or nobody halts. Confirm the current store mechanics via `mobile-release`.

## Feature flags — deploy ≠ release
The highest-leverage safety tool: ship the code dark, turn it on gradually, turn it off instantly.
- **Kill switch on anything risky.** In an incident, a flag flip is the fastest mitigation — faster
  than a rollback, far faster than a store build.
- **Default off**, and make the off path the safe path. A flag whose "off" state is untested isn't a
  safety net.
- **Flags are temporary.** Remove them once a feature is fully rolled out — permanent flags multiply
  code paths nobody tests. Track them with an owner and a removal date.
- **Mobile flags need a remote config** the app fetches, plus a sane cached default for offline/first
  launch.
- Don't put authorization behind a feature flag; that's an auth decision (`backend`).

## Versioning
- **Semantic versioning** for libraries and APIs — the contract meaning matters to consumers.
- **Mobile** — a user-facing version plus a build number that **must increase on every store upload**.
  A duplicate build number is a common upload rejection. Automate the bump in CI (`ci-cd`).
- **Runtime version** (Expo) is what an OTA matches against — changing it deliberately splits your
  update channels. Understand it before touching it (`expo`).
- **Tag the release commit** and generate notes from the merged PRs so the changelog isn't hand-written.
- **APIs** — additive changes need no version; removals/renames/narrowing do, with a published
  deprecation window (`api-tooling`).

## Cadence and trains
- **Small and frequent beats large and rare.** A small release has a small blast radius and an obvious
  culprit when something breaks. Large batched releases are the main reason rollbacks are scary.
- **A release train** (a fixed schedule; whatever's ready and green goes) removes the "hold the release
  for my feature" negotiation. Anything not ready catches the next train.
- **Mobile has store review latency** — plan a buffer, and keep the hotfix path separate from the train.
- **Freeze windows** (holidays, high-traffic events) are legitimate; agree them in advance rather than
  arguing during an incident.

## Hotfix path — define it before the incident
1. **Mitigate first** — flag off, halt the rollout, or roll back. Restore service, then investigate
   (`ENGINEERING.md`).
2. **Branch from the released tag**, not from the development branch — you want *only* the fix.
3. **Smallest possible change**, reviewed and tested (`checklists` pre-merge, scoped).
4. **Ship by the fastest safe mechanism** — OTA for JS on mobile, a normal deploy on web, an expedited
   store review only if genuinely warranted (it's a limited resource).
5. **Merge the fix forward** into the main branch — hotfixes lost on a release branch reappear as
   regressions. This step is skipped constantly.
6. **Postmortem** in `investigations/`, blameless, focused on why it was *possible* (`retro`).

## Rollback — the plan that must exist and must be tested
- **Name the rollback mechanism per surface**: web → redeploy the previous artifact; mobile OTA →
  republish the previous update; mobile store → **halt the rollout** (you generally cannot un-ship a
  binary — users who installed it keep it, which is why staged rollout matters); desktop → previous
  installer + update feed pinned; database → the down migration, or a forward fix.
- **Schema changes constrain rollback.** Once a destructive migration runs, rolling back the app may
  hit a schema it can't read. Expand→migrate→contract keeps rollback possible (`database`).
- **Test the rollback** on staging. An untested rollback is a hope.
- **Write it down before release** — the exact commands, who can run them, and the halt criteria.
  Nobody composes a rollback plan calmly at 2am.

## Output — a short release plan
```text
Change: <what's shipping, and what kind of change it is>
Mechanism: <OTA | store build | deploy | flag> — <why this one>
Rollout: <all-at-once | staged X%→Y%→100% | canary | flag %> — <why>
Guardrails: <flag name / halt criteria / the metrics being watched>
Rollback: <exact mechanism> — tested: <yes/no>
Version: <version + build number>, tag <tag>
Watch: <metrics + window> → post-release gate (`checklists`)
Risks: <what could still go wrong, and the trigger to act>
```

## Guardrails
- **Never publish, deploy, submit, or roll out anything without explicit confirmation.** State exactly
  what will run and who it reaches, then wait.
- **No rollout without monitoring** — say so plainly rather than proposing a staged rollout the team
  can't observe.
- **No release without a tested rollback**, or an explicit accepted risk recorded as such.
- **Never assert a store rule, rollout limit, or platform requirement from memory** → `learn` or
  `mobile-release`, cite source + date, mark unverified `Needs-validation`.
- **Verify OTA compatibility** (runtime version, native deps unchanged) before recommending one — a
  wrong OTA can hard-crash the installed app on launch.
- **Old clients stay live.** Check that a contract change is backward-compatible for supported binaries.
- **Right-size** — say when canary/blue-green is more machinery than the change warrants. Most changes
  need a flag and a small staged rollout, not a platform project.
- Record the release plan and any incident in `investigations/` (`STYLE.md`).
