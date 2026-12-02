---
name: product
description: Orchestrate a raw idea into a market-ready product — the conductor that drives the whole journey (validate → define → design → plan → build MVP → launch → feedback loop) through GATED phases, pulling in every role's lens (PM/owner, architect, eng lead, engineer, ops, QA, business, end-user) and every shipkit specialist in the right order. Generates the living doc set (product plan, PRD, ADRs, roadmap, test & launch plans) and hands off to start-story to actually build. Use for "I have an idea…", "turn this into a product", "plan this product end-to-end", "take this to market".
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, Skill, Agent, WebFetch, WebSearch, Artifact, AskUserQuestion, TodoWrite
---

# Product (idea → market-ready, orchestrated in gated phases)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, "should we build this?", tradeoffs)
and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, plain English, structured output). This skill
is the **conductor**, not a new specialist — it **sequences the skills shipkit already has** and the
**role lenses from `perspectives`** into a disciplined idea-to-market flow. Depth lives in the skills
it calls; this skill owns the *order, the gates, and the docs*.

## Core discipline — GATES, not one giant plan
The value is **not** designing the whole product in one turn — it's running phases **in order, pausing
at each gate** for the user to approve before spending effort on the next. This prevents the classic
failure: building the wrong thing beautifully. At every gate: summarize what the phase produced, state
the recommendation, and get a go/no-go (AskUserQuestion). **Never skip ahead; never build before the
idea is validated and the MVP scope is agreed.**

Use `TodoWrite` to make the phases visible, and generate/update the **living plan doc** as you go
(`docs/product/PRODUCT-PLAN.md` — see templates). Scale the rigor to the idea: a weekend tool gets a
light pass (say you're collapsing phases); a regulated healthcare product gets the full treatment.

## The phases (each ends in a gate)

### Phase 0 — Frame & validate the IDEA (before anything else)
Delegate the "should we build this?" question to the **`product-reviewer`** agent + the **PM/PO lens**
(`perspectives`). Establish: the **problem** (whose, how painful), the **user**, the **value**, the
**market** (who else solves it — fetch real signals via `learn`/`WebSearch`), and the **riskiest
assumption**. Output a one-page concept + a **kill/continue** recommendation.
→ **Gate 0:** worth pursuing? Sharpen, pivot, or stop. *Don't design until this is yes.*

### Phase 1 — DEFINE the product (scope the right thing)
PM/owner lens. Turn the idea into a **PRD**: target users + top jobs-to-be-done, the **MVP slice**
(smallest thing that delivers the core value — ruthlessly cut), explicit **non-goals**, success
metrics, and constraints (platforms — web/mobile/TV/desktop/kiosk; regions; compliance if regulated).
Generate `PRD.md`.
→ **Gate 1:** is this the right scope? Is the MVP truly minimal?

### Phase 2 — DESIGN the system (how it's built)
Delegate to **`architecture`** (right-sized to stage; ADR) + pull in the specialists the idea implies:
`integrations` (SDKs), `compliance` (regulated data — audit/residency), `i18n` (multi-region),
`state-data` (data shape, local-first, SQL/NoSQL), `mobile-release` (target platforms/stores). Produce
the system design + key **ADRs**, and the tech-stack decision (fits the team + stage).
→ **Gate 2:** does the design fit the stage, budget, and constraints? What breaks at 10×?

### Phase 3 — PLAN delivery (make it buildable)
Eng-lead + PM lenses. Break the MVP into a **prioritized backlog** (stories, sequenced by
value/dependency/risk), a rough **roadmap** (MVP → v1 → later), a **test strategy** (the pyramid, per
`testing`), **ops/observability** (logging/metrics/alerts; ties to `integrations` Sentry/Datadog), and
a **launch plan** (release channels, staged rollout, per-region — `mobile-release`). Name **risks +
mitigations** across all roles (dev, ops, business, legal). Generate `ROADMAP.md` + `TEST-PLAN.md` +
`LAUNCH-PLAN.md`.
→ **Gate 3:** approve the plan + the first MVP stories to build.

### Phase 4 — BUILD the MVP (execute the first increment)
Hand the top stories to **`start-story`** (plan→build→review→test with gates) — one slice at a time,
not the whole thing at once. Use the review agents (`reviewer`, `security-reviewer`, `a11y-reviewer`)
and `tester`. Keep the plan doc + `investigations/` updated. Ship the MVP increment.
→ **Gate 4:** MVP increment done + verified. Continue to next slice or proceed to launch.

### Phase 5 — LAUNCH (get it to real users)
Execute the launch plan: `mobile-release`/`open-pr`/`ci-cd` as fits. Pre-register/staged rollout,
per-region, store or enterprise/MDM. Confirm before anything irreversible/outward-facing.
→ **Gate 5:** launched (or staged). Note what shipped.

### Phase 6 — CLOSE THE LOOP (feedback → enhance → repeat)
This is what makes it *market-ready*, not just launched. Set up the **closed feedback loop**:
- **Gather** — analytics/RUM (`integrations`), crash/error rates (Sentry), store reviews & ratings,
  support tickets, in-app feedback, and direct user/stakeholder input.
- **Triage** — cluster into themes (bugs, friction, requests); weigh by frequency × impact.
- **Feed back** — turn the top signals into backlog items on the roadmap; the loop returns to Phase 3.
- **Report** — use `meetings` for the status/retro cadence; `retro` to promote lessons into `CLAUDE.md`.
Generate `FEEDBACK-LOOP.md` (what's measured, where it goes, who acts). → the product now *iterates*.

## Every-role coverage (so nothing is missed)
At the relevant gate, check the idea through each lens (via `perspectives`) — don't let one role's blind
spot ship: **PM/owner** (value, scope), **architect** (design, scale), **eng lead** (delivery, debt),
**engineer** (feasibility), **ops/SRE** (run it, observe it, on-call), **QA** (how it fails, edge cases),
**security/compliance** (data, authz, regs), **business/CxO** (cost, market, ROI — `perspectives` CxO),
**end-user & general audience** (is it usable, wanted, reviewed well — a11y + the feedback loop).
Name any role whose concern is unaddressed as a risk.

## Docs — generate the right ones, scalably (on demand, not all always)
Write to `docs/product/`. `PRODUCT-PLAN.md` is the **living index** that links the rest; generate the
others **as each phase warrants** (don't dump empty templates). Use `templates/` as skeletons; fill
with real content, never leave `{{placeholders}}`. The doc set can extend — if the product needs a
data-flow doc, an API contract, a threat model, a runbook, generate it (or fetch the format via
`learn`). Keep docs terse, decision-focused, and updated as gates pass — stale docs are worse than none.

**A shareable one-pager:** when the user wants to show stakeholders, render a visual summary via
`Artifact` (internal only — never impersonate a real org; per the Artifact rules). Offer it, don't force it.

## Guardrails
- **Gates are mandatory.** Summarize → recommend → get go/no-go each phase. Never build before Gate 3.
- **Ruthless MVP.** The most valuable move is cutting scope to the true core — push back on "v1 = everything."
- **Delegate, don't re-implement.** Call the owning skill/agent; this skill conducts, it doesn't duplicate.
- **Market/《facts》via `learn`** — competitor/market/regulation/pricing claims get fetched + cited, never guessed.
- **Advisory + confirm** before irreversible/outward steps (launch, spend, store submission).
- **Scale the ceremony to the idea** — collapse phases for something small, and say you're collapsing.
- **Regulated product** → `compliance` is not optional; flag it at Phase 0 and thread it through.
