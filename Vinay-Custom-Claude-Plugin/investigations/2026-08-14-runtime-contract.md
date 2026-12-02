# 2026-08-14 — RUNTIME contract + terseness budget (shipkit 0.20.0)

## What
Two developer complaints: chat output too long to skim, and log-producing commands ran where the
developer couldn't re-read them (in-tool capture → truncated, unscrollable, "print that again").

- **New `plugins/shipkit/RUNTIME.md`** — fifth shared contract, loaded by `work` with the other four.
  Owns command execution: announce-before-run, localhost-first, terminal visibility, ports, tunnels.
- **`STYLE.md:19-45`** — hard ~6-line budget + default output shape + "terse ≠ lossy" (facts survive
  compression; if a fact doesn't fit, the budget yields, not the fact).
- **`skills/work/SKILL.md`** — loads RUNTIME in the same single orientation Bash call; port detection
  added to the project scan; new **Step 2.6** (ask-once for ports/tunnel, deferred to first need)
  placed **above `END CORE`** so it governs every turn, not just when the routing map is read.
- **6 execution skills** cite RUNTIME with their specific trap: `get-it-running`, `docker`, `infra`,
  `expo`, `debug`, `checklists`.
- **`scaffold-workspace`** + its `templates/CLAUDE.md` — writes a `## Ports & URLs` table.
- Version 0.19.0 → 0.20.0 in both manifests + CHANGELOG entry.

## Why
- Terseness rules already existed but were all *principles* ("minimum tokens", "output short").
  Principles lose to habit under pressure; a **number and a template** are matchable. Paired with the
  no-context-loss clause so brevity can't become omission.
- The in-tool/visible-terminal split is by **property, not taste** (finite + verdict-only vs
  streaming + human-must-read), so it's decidable at call time. Both halves matter: capture everything
  and the developer goes blind; run everything visibly and self-verification (ENGINEERING.md) breaks.
- Localhost-first names the **sticky-context trap** specifically (`docker context`, `kubectl`,
  cloud CLI profiles) — a plain `docker compose up` can hit production with no visible evidence in
  the command itself.

## How verified
- Both JSON manifests parse (node), versions synced at 0.20.0, CHANGELOG top matches.
- All 8 `${CLAUDE_PLUGIN_ROOT}/*.md` refs resolve (`X.md` hit is a pre-existing prose placeholder in
  `self-check/SKILL.md:36`, not a broken link).
- Orientation Bash block runs clean on this repo — port detection silent when nothing to find (no
  spurious "none detected" noise).
- **Port detection tested against a fixture**: caught `:3001` (.env.example), `:5432` (compose list
  form), `:5173` (script `--port` flag).
- **Bug found and fixed during that test**: the compose regex was anchored `^\s*-?\s*`, matching only
  the block-list form and silently missing inline `ports: ["3001:3001"]`. Would have produced a
  confidently incomplete list in the ask-once question. Now matches inline, list, and unquoted forms.

## Edge cases / follow-ups
- Two markdownlint MD034 warnings in `templates/CLAUDE.md:108-109` (bare URLs) left deliberately —
  backticks would kill terminal linkification, which is the feature's point.
- Port detection is heuristic (regex over config); the ask-once confirm is the correction step. Ports
  set outside the repo (shell env, IDE run config) can only come from the developer.
- Not yet applied: `ci-cd`, `mobile-release`, `database`, `backend` also run commands but their traps
  are less acute. Add if they surface in practice.
