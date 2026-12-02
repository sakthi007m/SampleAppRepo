---
name: start-story
description: Run a story/feature through the team's SDLC flow — plan, implement, review, test — using the plugin's role subagents with a gate between phases. Use for "start a story", "work this ticket", or a feature request to do the standard way.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, Agent, TodoWrite
---

# Start a story (SDLC/agile flow)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, ask-when-blocked, notes to
`investigations/`) and `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (Staff-Engineer/SRE reasoning across
all phases: first-principles, edge cases, tradeoffs-before-code). The subagents already inherit
both — don't re-explain them per delegation.

Story / request: **$ARGUMENTS**

Run the story through the phases below using the plugin's role subagents. There is a **gate between
each phase** — don't roll ahead without the user's go-ahead, because each phase's output is what the
next depends on. Track the phases with TodoWrite so progress is visible.

## Phase 0 — WORTH BUILDING? (gate; skip only if the user says it's already decided)
For a new feature or anything with non-trivial cost, delegate to the **product-reviewer** first:
should we build this, what's the value, is there a smaller/simpler slice or a reason not to?
Relay its verdict. **Stop** — if it says reconsider/cut, resolve with the user before planning.
(Skip for a clear bug fix or an explicitly pre-approved task — say you're skipping.)

## Phase 1 — PLAN (gate)
Delegate to the **planner** subagent with the story. Relay its plan. **Stop and ask for approval or
changes.** Don't write code yet. If the planner returned open questions, resolve them with the user
first.

## Phase 2 — IMPLEMENT (gate)
Once the plan is approved, delegate to the **implementer** subagent with it. When it reports back,
summarize the diff. **Stop** — confirm the user wants to proceed to review (they may want to eyeball
the code first).

## Phase 3 — REVIEW (gate)
Delegate to the **reviewer** subagent (it inspects `git diff`). Run these in parallel with it when
they apply: the **security-reviewer** if the change touches auth, API calls, user input, or
sensitive data; the **a11y-reviewer** if it adds or modifies user-facing UI. Relay findings. If
there are blocking issues, loop back to the implementer to fix them, then re-review. **Stop** once
review is clean or the user accepts the remaining nits.

## Phase 4 — TEST & VERIFY
Delegate to the **tester** subagent — this is **Act → Verify** in the OODA loop: exercise the change
and monitor its real impact (behavior/metric/error improved, no new regressions). Relay the verdict
— what ran, what passed/failed, what's unverified. If it didn't actually improve, loop back to the
implementer (Observe → Orient again); don't declare success on a passing typecheck alone.

## Phase 5 — PRODUCTION READINESS (for anything shipping)
Run the production-readiness checklist (`prompts/production-readiness.md`): tests, failure/rollback,
observability (logs/metrics/alerts), security, performance/scale, fit. Report a qualitative verdict
(ready / ready-with-follow-ups / not ready) + blocking items. **No numeric score.** Skip for a
trivial change, but say so.

## Done
Summarize (terse): the shipped change, review status, test verdict, anything unverified. Remind the
user nothing was committed or pushed (their call). **Ensure a work-log entry exists in
`investigations/`** (the implementer/tester should have written it per STYLE.md; if not, add it
now): what changed, why, how verified, follow-ups. Then offer to commit — if yes, follow the
plugin's `GIT.md` (no AI/co-author trailers, no secrets, short bullet message framed by project
value, ticket ref if the story has one). Once committed, offer `open-pr` to raise the PR — it folds
the review/security/a11y/test verdicts from this story into the PR body.

## Notes
- Keep phases distinct — the value is the gates, not speed. Don't let one agent do all four jobs.
- If the repo has a workspace CLAUDE.md, every subagent already follows it; don't re-explain
  conventions in each delegation — just pass the story/plan and let them read the repo.
- For a tiny change the user explicitly calls trivial, it's fine to collapse plan+implement — but
  say you're doing so.
