---
name: debug
description: Diagnose and fix a bug in an EXISTING app — reproduce → root-cause → fix → verify, checking past investigations first. Traces the full stack, because a frontend symptom may root in the backend or database — it follows the data across sibling repos (FE/BE) and monorepo apps, picking the right one (asks if unclear). Backend and DB access is READ-ONLY by default — writes and migrations only on explicit request. Handles regressions ("it was fine before" → git-bisect to the culprit commit) and deep runtime bugs (races, memory leaks, flaky behavior, native crashes) with runtime evidence, and explains the root cause + fix + how to avoid the class. Use for "this is broken", "debug this", "why does X fail", "it worked yesterday", a crash/stack trace/red screen/leak/flaky test. For BUILDING something new use start-story.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, Agent, AskUserQuestion, TodoWrite
---

# Debug (root-cause a broken thing)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, one-line findings `file:line → cause → fix`, signal
confidence, ask when blocked) and `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` — this skill **is** the OODA
loop on a frontend/mobile bug: Observe → Orient → Decide → Act → Verify. Reason deeply, output short.
Fix the **cause, not the symptom** — a fix you can't explain is a guess.

Per `${CLAUDE_PLUGIN_ROOT}/RUNTIME.md`: **reproduce locally.** Never mutate a shared/production
resource to test a theory — if it only reproduces there, say so and ask. When you need the developer
to watch logs while reproducing (a dev server, a container, a watcher), put it in a **visible VS Code
terminal** and tell them what to look for — don't capture the stream in-tool where they can't scroll
back to the moment it broke.

## Step 0 — Check organizational memory FIRST (before diagnosing)
Per STYLE.md, grep `investigations/` for this symptom/error/area before theorizing.
```bash
ls investigations/ 2>/dev/null && grep -ril "<key error term>" investigations/ 2>/dev/null
```
Prior write-up? Say so ("we saw this on <date> — root cause was X"), start from that, and note
whether the new fix is a recurrence.

## Backend & database safety — READ-ONLY by default (applies whenever you touch BE/DB)
Debugging may take you into a backend repo or a database. Reading is always fine; **changing state is
not, unless the user explicitly asks.**
- **Database — inspect, never mutate on your own.** Allowed without asking: `SELECT`, `EXPLAIN`,
  `\d`/`DESCRIBE`/schema inspection, reading migrations, `COUNT`, checking indexes — anything
  **read-only**. **Requires an explicit user go-ahead:** `INSERT`/`UPDATE`/`DELETE`, `DROP`/`ALTER`/
  `TRUNCATE`, running a migration, seed/reset scripts, or any write — even "just to test the fix."
  State what you'd run and why, and let the user say yes. **Never run a destructive query to
  reproduce or verify a bug.** Prefer a read replica / local/dev DB over anything shared; **never
  touch production data** without explicit, specific confirmation.
- **Backend code** — read freely to trace; **edit** it (the fix) under the same rule as any code
  change: propose, then apply when it's the agreed root-cause fix. A BE fix still gets a review pass
  (`reviewer` / `security-reviewer` if it touches auth/data) and verification before done.
- **Secrets** (`.env`, DB URLs, tokens): use the KEY names, never read out or log the VALUES
  (per `${CLAUDE_PLUGIN_ROOT}/GIT.md`). A connection string is a secret — don't echo it.
- Don't have DB access / the right client? Say so and tell the user what to run, rather than guessing
  at the data.

## Step 1 — Observe (facts before theories)
Get a **real signal**, not the symptom description. Reproduce it; capture actual output from the
surface that fits the stack — don't guess from the description alone:
- **React / Next.js (web):** browser console error + stack, failing network request
  (status/response), hydration/SSR mismatch warning, `next build` / `tsc` output. Drive it with the
  `tester` agent (Playwright) if the repro needs the running app.
- **React Native / Expo:** Metro output, red-screen stack, `adb logcat` (Android) / device console
  (iOS), React Native DevTools. Note: JS error vs native crash are different worlds.
- **Build/type/lint:** the exact failing command and its first real error line (not the summary).
Restate the bug in one line: *expected X, got Y, under condition Z.* Can't reproduce? Say so and ask
for the missing repro step — don't fix blind.

## Step 1.5 — Which repo/layer? (multi-repo & full-stack folders)
Before diagnosing, know **where** you're looking. If the folder has sibling repos (`frontend/` +
`backend/`) or monorepo apps (`apps/*`), or is FE+BE together:
- **Pin the app** the symptom surfaces in (the one that renders/crashes). If several could, **ask
  which** (or confirm from the error/URL/stack) — don't grep a random one.
- **Then follow the data, not the folder.** A frontend symptom (wrong/missing data, a 500, a slow
  screen) frequently roots **one layer deeper** — the API, a service, or the DB. You are allowed to
  open the sibling **backend** repo and read its code to trace the cause; say you're crossing into it
  (*"the 500 comes from `be/` — reading the API handler"*). The fix may belong in the BE, not the FE.

## Step 2 — Orient (form a hypothesis that fits the evidence)
- Trace the **full path** across boundaries (systems thinking): a UI symptom may root in the API,
  cache, build, auth, state, a race — **or the backend/database**. Follow it across repos; don't stop
  at the first file or assume it's a frontend bug because it *showed up* on the frontend.
- **Full-stack trace:** UI → network call (status/payload) → API route/handler → service/business
  logic → **data layer / DB query** → the data itself. Find the first hop where expected ≠ actual;
  that's where the cause lives. Read the BE repo's code to do this — reading is always allowed.
- **DB checks are read-only by default** (see the DB-safety box below) — inspect schema, run a
  `SELECT` to confirm the data is wrong, check a migration. Never mutate to "test a fix" without asking.
- Use the fitting mental model from ENGINEERING.md: **5 Whys** (past the symptom), **Inversion**
  ("how could this fail?"), **Occam** (simplest cause that fits), **cause ≠ correlation** ("broke
  after the deploy" is a hypothesis, demand evidence). `git log`/`git blame` the suspect area.
- State the hypothesis + its evidence. Mark confidence (Verified / Probable / Needs-validation).

## Step 2.5 — "It was fine before" → regression hunting
When the bug is a **regression** (worked/was fast before a change), don't hunt blind — find the exact
change that introduced it:
- **Pin the last-good state.** When did it last work (a commit, a release, a date)? Get that reference.
- **Diff good→bad.** `git log --oneline <good>..HEAD` and scan for the suspect area; `git diff <good>..HEAD -- <path>`. A dependency bump counts — check lockfile changes and `deps` history.
- **Bisect when the range is large / cause unclear.** `git bisect start; git bisect bad; git bisect good <ref>` — ideally scripted with a repro command (`git bisect run <cmd>`) so it auto-finds the exact commit. This turns "somewhere in 200 commits" into one commit, fast.
- **Then root-cause that commit** (not just revert it) — understand *why* that change broke it, so the fix addresses the cause and you don't reintroduce it. Reverting is a mitigation, not always the fix.
- Note in the postmortem that it was a regression + the culprit commit — feeds the prevention ladder (a test that would have caught it).

## Step 2.6 — Deep runtime bugs (races, leaks, flaky, native crashes)
Some bugs don't yield to reading code — they need runtime evidence:
- **Race conditions / timing** — intermittent, order-dependent, "works when I step through it". Add
  timestamped logging around the suspect async paths; look for unguarded shared state, missing
  `await`, effect cleanup, stale closures. Reproduce with throttling. The fix is usually
  synchronization/ordering, not a `setTimeout` band-aid (that hides it).
- **Memory leaks** — growth over time, eventual jank/crash. Chrome DevTools **Memory** panel (heap
  snapshots — compare two, find detached nodes / retained listeners); RN: watch native memory. Common
  causes: listeners/subscriptions/timers not cleaned up on unmount, growing caches, closures holding
  large objects. Confirm with snapshots, don't assume.
- **Flaky behavior / flaky tests** — reproduce by **running repeatedly** (loop the test/action);
  isolate the nondeterminism (time, network order, animation, shared state, test-pollution). A flaky
  test is a real bug or a real test bug — never just retry it away.
- **Native crashes (RN/Expo)** — a JS error and a native crash are different worlds. Symbolicated
  stack from `adb logcat` (Android) / device console + `.crash`/`.ips` (iOS) / the crash reporter
  (Sentry). Native crash → often a native module, threading, or a config/build issue, not JS logic.
- **CPU/jank at runtime** — profile (Performance panel / Reanimated / systrace) rather than guess;
  this overlaps `performance` — route there if it's a speed problem rather than a correctness one.
Capture the runtime evidence (snapshot, trace, log excerpt) in the postmortem — that's what makes a
hard bug reproducible next time.

## Step 3 — Decide (safest root-cause fix)
Test the hypothesis against evidence first (a probe, a log, reading the code path). Then pick the
**smallest reversible** change that fixes the root cause — weigh blast radius. For a non-obvious
cause, present the fix + one-line why before applying. Climb the **prevention ladder**: could a
type, guard, lint rule, or test kill this whole *class* of bug, not just this one?

## Step 4 — Act (one change at a time)
Apply the fix so cause and effect stay legible. If more than a tiny edit, consider handing it to the
**implementer** agent. Don't bundle unrelated cleanups in.

## Step 5 — Verify (prove it, don't assume it)
Delegate to the **tester** agent (or re-run the repro yourself): exercise the real flow, confirm the
symptom is gone **and no new regression** appeared. A passing typecheck alone is NOT verification of
a behavior bug. Didn't improve? Loop back to Observe — don't declare success.

## Done — write the postmortem
Per STYLE.md, append a work-log entry to `investigations/YYYY-MM-DD-slug.md`:
- **What** — the bug + the fix (files, `path:line`).
- **Why** — the root cause in one sentence (not the symptom).
- **How verified** — what you ran and the outcome.
- **Prevention / follow-ups** — the class-level guard (test/type/lint); note if a recurrence of an
  earlier entry.

**Explain it to the user (in chat, plainly) — not just log it.** Close with *what it was* (root cause
in plain words), *why it happened*, *what you changed*, and *how to avoid the class* — so the team
learns, not only the file. This is the "suggest & explain the way it was" a lead/reviewer wants; keep
it terse (STYLE.md). Then offer to commit per `GIT.md` (no AI trailers, ticket ref if given). Don't
commit unasked.

## Live incident? (production is down)
Running-in-prod outage, not a dev bug: **Mitigate → Restore → Investigate → Prevent**
(ENGINEERING.md). Roll back the suspect change / disable the flag FIRST; do root-cause forensics
after users are back. Ask "what changed? what's impacted? how do we restore?" — not "who caused it?".

## Notes
- Don't guess-and-retry (change five things and re-run). One hypothesis, one change, one check.
- Trivial, obvious typo-level bug? Collapse the loop — but say you're collapsing, and still verify.
