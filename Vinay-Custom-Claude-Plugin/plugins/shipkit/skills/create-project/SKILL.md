---
name: create-project
description: Scaffold a brand-new frontend/mobile project from the official template, then hand off to environment setup + workspace docs. Use to START A NEW app from nothing — "create a new Next.js app", "new Expo project". For a feature in an EXISTING repo use start-story; for docs on one use scaffold-workspace.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Write, Edit, Glob, Grep, Bash, AskUserQuestion
---

# Create a new project (greenfield scaffold)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, ask-when-blocked) and
`${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` ("should we build it?", boring-and-proven over trendy).
Scaffold from the **official template** — never hand-roll a skeleton when a maintained `create-*`
CLI exists. Per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`, always run `create-*@latest` and **report the
versions it actually installed** rather than assuming — the commands below are a baseline (current
as of 2026-07); the CLI's live output wins.

## Step 0 — Decide it's really a new project
- Is the target folder empty / non-existent? If it already has a `package.json`, this is the WRONG
  skill → `get-it-running` (existing repo) or `start-story` (add a feature). Say so and switch.
- Confirm the **target directory and project name** with the user. Use the path they give — never
  assume a drive/location (per the plugin's no-hardcoded-paths rule).

## Step 1 — Pick the stack (ask only what you can't infer)
If the user already named the stack ("new Next.js app"), skip the question. Else ask one crisp
question (AskUserQuestion) with the real options:

| Stack | When |
|---|---|
| **Next.js** | Web app needing SSR/RSC, routing, a backend-for-frontend |
| **React SPA (Vite)** | Client-only web app, dashboard, no SSR needed |
| **Expo (React Native)** | Mobile (iOS/Android), or universal — the recommended RN path for most new apps |
| **Bare React Native** | Mobile needing full native control from day one / a constraint Expo can't meet |

## Step 2 — Scaffold from the official CLI (baseline as of 2026-07)
Detect the user's package manager preference if stated; else default to what's on PATH. Run
`create-*@latest` so the newest stable lands, then report the installed versions.

```bash
# Next.js (App Router, TS, Tailwind, ESLint, Turbopack, @/* alias — the --yes defaults).
# NOTE: create-next-app now also writes AGENTS.md + CLAUDE.md by default — keep them (see Step 4).
npx create-next-app@latest <name> --yes
# ...or omit --yes to walk the prompts (TypeScript / linter / React Compiler / Tailwind / src dir /
# App Router / import alias / AGENTS.md).

# React SPA (Vite) — react-ts template. Node 20.19+/22.12+.
npm create vite@latest <name> -- --template react-ts

# Expo — default template (Expo Router + TypeScript), pinned to the current SDK.
npx create-expo-app@latest <name> --template default@sdk-57
# other templates: blank | blank-typescript | tabs | bare-minimum ; --no-agents-md skips AI files.

# Bare React Native (no framework) — only if the user needs full native control.
npx @react-native-community/cli@latest init <Name>
```

Prefer Expo for new mobile apps unless the user needs bare native (RN's own docs frame bare as the
"without a framework" path). If unsure which mobile route, ask.

## Step 3 — Verify the scaffold actually runs
Don't declare success on "files created." `cd` in, install if the CLI didn't, and launch once:
- Next.js / Vite: `npm run dev` → confirm it serves on the dev port.
- Expo: `npx expo start` → confirm Metro comes up; RN: `run-android`/`run-ios` on a booted device.
Report the real outcome (per `ENGINEERING.md`). If it fails, symptom → root cause → fix.

## Step 4 — Hand off (don't duplicate the other skills)
The new project now needs an environment + workspace docs. Chain the existing skills instead of
re-implementing them:
1. **Environment** → `get-it-running` (bootstraps + smoke-tests; you may have done most of this in
   Step 3 — say what's already green so it doesn't redo it).
2. **Workspace docs** → offer `scaffold-workspace`. **Respect what the template already wrote:** if
   `create-next-app`/`create-expo-app` produced an `AGENTS.md`/`CLAUDE.md`, do NOT overwrite it —
   read it, and offer to augment it with the shipkit workspace conventions (context-first, per
   `scaffold-workspace` Step 2.5). A fresh Vite/bare-RN app usually has none → scaffold cleanly.
3. **First feature** → offer `start-story` for the first real story.

## Step 5 — Report
Terse: stack + the **actual versions installed** (read from the generated `package.json`), where it
was created, that it runs (or the blocking issue), which AI files the template already added, and
the offered next step. Do NOT commit or push — that's the user's call (per `GIT.md`); note that a
`create-*` CLI often `git init`s the folder, so mention if a repo was created.
