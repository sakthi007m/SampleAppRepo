---
name: deps
description: Safely upgrade dependencies — batch minor/patch, read the changelog before majors. Use for "update deps", "upgrade React/Next/Expo", "is anything outdated". Advisory, doesn't upgrade blind.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Edit, AskUserQuestion, TodoWrite
---

# Deps (safe dependency upgrades)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, signal confidence) and
`${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (smallest reversible change, blast radius, second-order
effects). **Run the version protocol in `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`** — this skill is
version-work by definition; detect what's installed from `package.json` + the lockfile, never from
memory.

Core principle: **a version bump is a change with a blast radius, not a chore.** Separate the boring
(safe, batchable) from the risky (majors — read before you leap).

## Step 1 — Detect the manager + what's outdated
```bash
ls pnpm-lock.yaml package-lock.json yarn.lock bun.lockb 2>/dev/null   # pick the matching manager
# then, using THAT manager (examples):
npm outdated 2>/dev/null || pnpm outdated 2>/dev/null || yarn outdated 2>/dev/null
npm audit --omit=dev 2>/dev/null | head -40   # known CVEs (advisory)
```
Report the outdated list grouped by risk: **patch/minor** (usually safe) vs **major** (breaking).
Flag any dep with a security advisory as priority regardless of bump size.

## Step 2 — Batch the safe bumps (minor/patch)
Semver minor/patch *should* be non-breaking. Propose them as **one batched update**, then verify —
don't hand-edit `package.json` version by version:
```bash
# update within existing ranges, then prove the app still builds/tests:
npm update    # or: pnpm update / yarn upgrade   (respects semver ranges)
```
After updating, **verify** (Act→Verify of the loop): `tsc`/typecheck, lint, unit tests, build. If
anything breaks, a "safe" bump wasn't — isolate the culprit (one at a time) and report it. Never
leave the tree red.

## Step 3 — Majors: read BEFORE you touch (the important part)
For each major bump the user wants, do NOT just change the number. First:
1. **Fetch the changelog / migration guide** for that exact version range (WebFetch/WebSearch) —
   the release blog, `CHANGELOG.md`, or the framework's upgrade guide.
2. Report, per major: **breaking changes that affect this repo**, required codemods, minimum
   Node/peer-dep bumps, and the rough effort. Cross-check peer deps (React major ↔ RN/Next ↔ types).
3. For framework majors, defer to the matching reference skill for the destination version:
   React → `react-web`, Next.js → `nextjs`, React Native → `react-native`, Expo SDK → `expo`
   (Expo SDK upgrades drive RN+React together — use `expo install --fix` / the SDK upgrade guide,
   not a raw `expo` bump).
Then let the user decide which majors to take now. Do approved ones **one major at a time**,
verifying after each (Step 2's checks). One change, one check — cause and effect stay legible.

## Step 4 — Lockfile + report
Commit the lockfile with the manifest (never one without the other). Summarize: what bumped, what
was deferred and why, any CVE resolved, anything left `Needs-validation` (couldn't fully verify).
Leave an `investigations/` entry for a consequential upgrade (what/why/how-verified).

## Notes
- **Respect the project's manager and its lockfile** — don't switch npm↔pnpm↔yarn as a side effect.
- Don't upgrade what isn't causing pain unless there's a CVE or concrete reason (YAGNI). "Newest"
  isn't a goal; "supported, secure, and stable" is.
- Never commit/push unasked (GIT.md). Propose the plan; the user takes the risk knowingly.
