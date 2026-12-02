---
name: okrs
description: Help engineering leads set, track, and score OKRs (Objectives and Key Results) that drive business outcomes — not technical activity. Drafts well-formed OKRs (catches tasks-disguised-as-KRs, enforces the 70/30 business-vs-excellence split and the 2-4 objectives / 2-5 KRs limits), cascades company → department → team → individual, tracks weekly against real git/PR/CI/DORA data, and facilitates honest quarter-end scoring + retro. Use for "write our OKRs", "are these good KRs", "track OKR progress", "score our OKRs", "align team goals". Fetches anything new via learn.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion, TodoWrite
---

# OKRs (outcome-driven goals for engineering)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (outcomes over activity, first-principles, "what's the
real goal?") and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, structured, plain English). This
is a **lead/manager** tool — it pairs with the eng-lead/CxO lenses in `perspectives`. The framework
below is the durable method; fetch anything current or unfamiliar (a company's specific goals, a
metric definition, a new framework variant) via `learn`.

## The one rule that matters most — outcomes, not tasks
A Key Result measures **a change in the world**, not work done. This is where most engineering OKRs
fail. Catch and rewrite task-shaped KRs:
- ❌ *"Migrate to Kubernetes"* · *"Upgrade .NET"* · *"Build a monitoring dashboard"* — these are **tasks**.
- ✅ *"Support 3× traffic with no downtime"* · *"Cut infra cost 20%"* · *"99.95% uptime"* — **outcomes**.
- The task may be *one way* to reach the outcome — but the KR names the result, so any path counts.
Test: "Could we hit this KR a different way?" If no, it's a task. "Is it a number that moved?" If no, sharpen it.

## Structure & the guardrails (enforce these when drafting)
- **Objective** — qualitative, inspiring, time-bound. *"Improve platform reliability."*
- **Key Results** — measurable, with a **baseline → target** ("uptime 99.5% → 99.95%"). No baseline = can't track.
- **Limits (say so if exceeded):** **2–4 Objectives**; **2–5 KRs** each. More = diluted focus.
- **The 70/30 split:** ~70% of KRs should be **business-impact** (customer/revenue/retention), ~30%
  **engineering-excellence** (platform health, tech debt, DX). Flag if it's all infra and no business.
- **Include tech debt / platform health** as a first-class objective — velocity and reliability depend
  on it; don't let it be the thing that's always deferred.
- **Ambition:** target a **0.7–0.8** score. If everything lands at 1.0, they weren't ambitious enough.

## Alignment & cascade (never disconnected goals)
Engineering OKRs derive **from** company objectives — trace the line:
**Company OKR → Engineering Dept → Team → (optional) Individual.**
When drafting, start from the company/business goal and ask "what must engineering change for that to
happen?" A KR that doesn't ladder up to a business objective is a red flag — surface it. Fetch the
company's actual current goals from the user (or a linked doc) — don't invent them.

## Tracking weekly — against REAL data, not vibes
Many KRs map to metrics shipkit can read from the repo/PRs/CI — pull them, don't ask the user to
hand-count. **DORA + delivery metrics:**
- **Deployment frequency** — releases/tags/deploys over time (`git tag`, release history, CI runs).
- **Lead time for change** — commit → production (PR opened→merged→released timestamps).
- **Change-failure rate** — % of releases needing a hotfix/revert (revert commits, hotfix tags, incident log).
- **MTTR** — incident open → resolved (from the incident record / `investigations/`).
- **PR review time, CI duration, test coverage, defect leakage, velocity** — from PRs, CI logs, coverage reports.
Gather what's derivable (reuse the git/PR reads from `meetings`), state each metric's **current value
vs the KR target**, and mark the KR **on-track / at-risk / off-track**. For metrics living in an
external tool (Jira, Azure DevOps, Grafana, Power BI, SonarQube), say what to read there — don't guess
the number. Cadence: **weekly progress review** (this), monthly leadership summary, quarterly define/score.

## Scoring & retro (quarter-end)
Score each KR **0.0–1.0** (1.0 achieved · 0.7 strong · 0.5 partial · <0.4 missed) against its
baseline→target. Then facilitate a short retro (pair with `retro`/`meetings`): what moved the metric,
what didn't, were they mis-scoped or under-ambitious, what carries to next quarter. Honest scoring > a
green board — a board of all-1.0s means aim higher next time.

## What to actually do (per request)
1. **Drafting** → start from the company goal, propose 2–4 Objectives with baseline→target KRs, run the
   guardrail checks (outcomes-not-tasks, 70/30, limits, tech-debt present, ambition), and write
   `docs/okrs/OKRS-<quarter>.md` (template in `templates/`).
2. **Reviewing** existing OKRs → grade each KR against the rules; rewrite task-shaped ones; flag
   missing baselines / no business ladder / >limits. Terse findings: `KR → problem → rewrite`.
3. **Tracking** → pull the derivable metrics, show current-vs-target + status per KR, list what needs an
   external-tool read. Offer a weekly one-liner (ties to `meetings`).
4. **Scoring/retro** → score each KR, summarize, propose next-quarter adjustments.

## Guardrails
- **Outcomes, not tasks** — the whole point. Rewrite every task-shaped KR; don't let one pass.
- **No baseline, no KR** — a target without a starting number can't be tracked. Ask for it.
- **Ladder to business** — flag KRs that don't trace to a company objective (respect the 70/30 split).
- **Real numbers only** — pull metrics from git/PRs/CI where possible; for external tools, say where to
  look; **never invent a metric value.** Mark unknowns `Needs-validation`.
- **Advisory** — leads own the goals; you draft, grade, and track. Confirm before writing OKR docs.
- **Anything unfamiliar** (a metric definition, a company's framework, a tool's API) → `learn`, cited.
