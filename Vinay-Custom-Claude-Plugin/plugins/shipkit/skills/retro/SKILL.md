---
name: retro
description: Close the learning loop — mine investigations/ + git history for recurring patterns, then propose targeted CLAUDE.md convention updates. Use for "retro", "what have we learned", "update our conventions", or after a batch of stories/bugs. Advisory — proposes edits, you approve each.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, Edit, AskUserQuestion, TodoWrite
---

# Retro (turn work-logs into durable conventions)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory-first, signal confidence) and
`${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (prevention ladder: fix → why → why possible → prevent the
*class*). Goal: promote recurring lessons out of `investigations/` into the workspace `CLAUDE.md` so
every future session (and every teammate's AI) inherits them instead of re-deriving them.

**Advisory** — *propose* convention edits, let the user approve each. Never rewrite `CLAUDE.md`
wholesale or invent conventions the evidence doesn't support.

## Step 1 — Gather the evidence (one pass)
Read the durable record and recent change history:
```bash
ls investigations/ 2>/dev/null && echo "---" && \
  cat investigations/*.md 2>/dev/null | head -400
echo "=== recent history ==="
git log --oneline -30 2>/dev/null
```
If `investigations/` is empty or absent, say so — nothing to learn from yet; suggest the team start
leaving work-log entries (STYLE.md) and stop here.

## Step 2 — Find the signal (patterns, not one-offs)
What *recurs* — a single incident is history, a repeat is a convention waiting to be written:
- **Same root cause ≥2×** → a class of bug worth a guard (type, lint rule, test, or documented rule).
- **Same convention re-discovered** ("we always do X here") not yet in `CLAUDE.md`.
- **A gotcha that cost real time** (env quirk, build flag, API shape, platform diff iOS/Android/web).
- **A decision worth an ADR** — a significant tradeoff made once that future devs will question.
Rank by frequency × time-cost (Pareto). Ignore true one-offs — don't inflate conventions with noise.

## Step 3 — Propose targeted CLAUDE.md edits (advisory)
For each recurring signal, draft a **specific, minimal** addition to the workspace `CLAUDE.md`
conventions section (find it: `ls CLAUDE.md .claude/CLAUDE.md 2>/dev/null`). Present as:
- **Pattern** — what recurred (cite investigation dates/entries as evidence).
- **Proposed convention** — the exact line(s) to add, in the repo's existing CLAUDE.md voice.
- **Why** — the cost it prevents.
Use AskUserQuestion to approve / edit / skip each. Apply only approved ones with `Edit`. Match the
existing CLAUDE.md structure — don't restructure it.

## Step 4 — Suggest class-level guards (beyond docs)
Where a convention alone won't prevent recurrence, name the stronger guard (don't build it unasked —
propose it): a lint rule, a shared type/util, a test for the failure case, a CI check. One line each,
with the recurrence it addresses. Offer to implement the top one via `start-story`/`implementer`.

## Done
Summarize (terse): what recurred, which conventions were added to `CLAUDE.md` (approved only), which
guards were suggested. If the user wants, leave a short `investigations/YYYY-MM-DD-retro.md` entry
recording the retro. Nothing is committed unless the user asks (then follow `GIT.md`).

## Notes
- Advisory always: the user owns their `CLAUDE.md`. Propose, don't impose.
- Evidence-based: every proposed convention traces to a real, cited recurrence — no guesses.
- Keep it small: a few high-value conventions beat a bloated CLAUDE.md nobody reads.
