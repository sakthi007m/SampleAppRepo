---
name: scaffold-workspace
description: Generate an AI workspace (CLAUDE.md, SETUP, REPOS index, prompts, investigations) for an existing React/Next.js/RN/Expo repo by detecting its stack and grepping its real conventions. Use for "scaffold the workspace", "generate the CLAUDE.md", or setting up Claude Code for a repo.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Write, Edit, Glob, Grep, Bash
---

# Scaffold an AI workspace for a repo

Generate a project-wide Claude workspace **tailored to the target repo's real stack and
conventions** — never a generic dump. Investigate first; write second.

**Target directory:** if `$ARGUMENTS` is given, treat it as the target repo (or workspace folder to
create); else use the cwd. **Confirm the resolved target before writing anything.** Use relative
paths and the paths the user gives — never assume an absolute location or drive.

**Where to write — resolve the workspace ROOT first (multi-project folders).** Before writing, decide
whether this folder is one project or a container of several. Check for sibling projects:
`ls -d */ 2>/dev/null` then look for `package.json`/`go.mod`/`pyproject.toml`/`.git` inside each.
- **Single project** (or a monorepo — one repo, many packages) → write `CLAUDE.md`, `code/`, and
  `investigations/` at that project's/repo's **root**. (A monorepo IS one project here.)
- **Multi-project workspace** (several separate repos/apps side by side, e.g. `web/`, `api/`, `mobile/`,
  each its own project — often with their own `.git`) → this folder is the **workspace root**. Write
  the **shared** docs at the root **so they span every sub-project**, not buried inside one:
  - **root `CLAUDE.md`** — the workspace map: what each sub-project is (stack/role), how they relate
    (FE↔BE↔DB), and shared conventions. It points into each sub-project.
  - **root `ARCHITECTURE.md`** — how the sub-projects actually connect (the request path, the data
    stores, the contracts between them). One doc at the root, never duplicated per sub-repo — a UI
    and its backend share one architecture, and splitting it guarantees the halves drift.
  - **root `investigations/`** — one shared work-log for the whole workspace, so a cross-repo bug is
    recorded once where every sub-project's session can find it.
  - **root `code/REPOS.md`** — the index of the sub-projects (this is what `REPOS.md` is *for*).
  - Optionally a lean per-project `CLAUDE.md` inside a sub-repo **only if** it has heavy project-specific
    rules; keep shared knowledge at the root, not duplicated. Prefer root-level; add per-repo sparingly.
  - If the sub-projects each have their **own git**, the root itself may not be a repo — that's fine;
    the shared docs live at the root folder regardless (git-ignore step below applies per-repo).
- **Unsure which case** (e.g. one folder with app code AND a nested service) → **ask** which layout it
  is before writing, listing what you found. Don't bury shared docs one level too deep.

State the resolved root and confirm before writing.

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, ask-when-blocked) and
`${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles: extract real conventions, validate
assumptions against the code, don't cargo-cult).

## Guiding principle

CLAUDE.md is loaded every turn — it must EARN its place by changing behavior. Lead with rules and
routing; keep deep reference in read-on-demand files. Never invent conventions; extract them from
code with `file:line` proof. Can't verify something? Say so in the file rather than guess.

## Step 1 — Detect the stack (don't ask what you can detect)

Read the manifests and infer everything possible before asking anything:

- **`package.json`** — the primary signal. Inspect `dependencies`/`devDependencies` and `scripts`:
  - `next` → **Next.js** (check App Router `app/` vs Pages `pages/`; note the major version).
  - `react` + `vite`/`react-scripts`/`@remix-run` without `next` → **React SPA** (Vite / CRA / Remix).
  - `react-native` → **React Native**. Also look for `expo` → **Expo** (managed/bare).
  - `expo` in scripts (`expo start`) and an `app.json`/`app.config.*` → Expo confirmed.
  - Note: state libs (Redux/Zustand/Jotai), data libs (TanStack Query, SWR, Apollo), styling
    (Tailwind, styled-components, NativeWind), test/E2E (`@playwright/test`, `detox`, `jest`,
    `vitest`, `@testing-library/*`), path aliases (`tsconfig.json` `compilerOptions.paths`).
- **Monorepo?** Look for `pnpm-workspace.yaml`, `turbo.json`, `nx.json`, or a root `workspaces`
  field. If so, map each app/package and its stack.
- **Backend / non-JS sub-projects?** A folder here may hold more than a UI. Detect each sub-project's
  manifest: `pyproject.toml`/`requirements.txt` (Python → `python`), `*.csproj`/`*.sln` (.NET),
  `pom.xml`/`build.gradle` (JVM), `go.mod` (Go), `Gemfile` (Rails), `composer.json` (PHP). For each,
  note framework, entry point, test command, and the port it serves. Route detail questions to
  `backend`; the data layer to `database`; deploy/runtime to `infra`.
- **Data stores** — `docker-compose.yml` services, an ORM in the manifest, a `migrations/` folder,
  and `.env.example` keys like `DATABASE_URL` (the **name** only). Note engine + what it holds.
- **How the projects connect** — grep the UI for its API base URL env var name and the fetch/client
  layer; grep the service for its route prefixes and CORS origins. This is what `ARCHITECTURE.md`
  documents, and it's the most valuable thing a multi-project workspace can record.
- **Layout** — `Glob` the source tree ~2 levels deep; identify the app's layers (routes/screens,
  data layer, components, navigation, services, utils, native folders `android/` `ios/`).
- **Git host** — `git remote -v` → GitHub / GitLab / Azure DevOps / Bitbucket. Drives push/PR
  wording. Never hardcode an org; report what you find.

Only ask when a signal is genuinely ambiguous (e.g. two frameworks present, unclear which is primary).

## Step 2 — Extract real conventions (grep, don't assume)

Find the actual patterns the codebase uses, with `file:line` proof. What to look for depends on the
detected stack:

**All React/JS:**
- Data-fetching pattern (a query/hooks folder? a fetch wrapper? a BFF proxy layer?).
- Component/feature folder conventions, route/screen definitions, constants files.
- Auth mechanism and env var **names** — read `.env.example`, **never** `.env.local`/secrets.
- 1–3 recurring gotchas (generated dirs, keys that must line up, boundaries).
- **Git convention** — read `git log --oneline -20`: type prefix (`feat:`/`fix:`)? ticket-ref format
  (e.g. `ABC-123`, `#123`)? Fill the template's Git section from what you find.

**Next.js only (if detected):** server/client boundary (`"use client"`, `server-only`, RSC),
route groups, `app/api` handlers, SSR/hydration patterns, `next.config`.

**React Native / Expo only (if detected):** navigation lib (React Navigation / Expo Router),
native module usage, `app.json`/`app.config` + EAS (`eas.json`), platform-split files
(`*.ios.tsx`/`*.android.tsx`), Metro config, and the run toolchain (see Step 3 mobile section).

If the repo already has docs (`docs/`, `README.md`, an existing `CLAUDE.md`), read them and flag any
that look **stale vs. current code** in your report rather than copying them.

## Step 2.4 — Project context (ask — code can't tell you)
Fill the template's **Project context** section (who it's for, goal now, key decisions, constraints,
next/open). Infer what you can from README/docs/issues; for the rest **ask the user one batched
question** — this is orientation the code and git history don't hold. Keep each a single line. If the
user doesn't know or skips it, leave a `{{...}}` placeholder or drop the line — don't invent it or
block the scaffold. Never put secret values here (GIT.md).

## Step 2.5 — Existing docs: suggest, don't clobber (context-first)

Before writing any file that already exists in the target, **read it and judge it** — never
overwrite blindly:
- **File absent** → generate it (Step 3).
- **Present and good** (accurate, covers the stack, not stale) → **do NOT overwrite.** Say so:
  "`CLAUDE.md` already looks good — it covers X/Y correctly. I can add Z / refresh the stale part
  if you want." Offer the specific improvement; let the user decide. With full repo context, a
  targeted suggestion beats a rewrite.
- **Present but partial/stale** → propose the **smallest targeted edit** (the missing section, the
  outdated command), show what you'd change, apply only what the user approves.
Default to the minimal change that adds real value — you add context and guardrails, don't rewrite a
repo's working docs. When in doubt, show the diff and ask.

## Step 3 — Write the workspace files

Use `templates/` as the **shape and section skeleton**; fill each `{{...}}` placeholder with what
you detected. Do NOT leave placeholders unfilled. Write to the target:

- `CLAUDE.md`                  ← from `templates/CLAUDE.md` — rules, routing, stack, conventions, glossary
- `ARCHITECTURE.md`            ← from `templates/ARCHITECTURE.md` — how the system is built (see below)
- `SETUP.md`                   ← from `templates/SETUP.md` — setup + day-to-day usage
- `.rgignore`                  ← from `templates/.rgignore` — adjust the ignore list to the detected stack
- `code/REPOS.md`              ← from `templates/REPOS.md` — folder/layer (or monorepo) index; includes
  a **Projects in this workspace** table and a service section when a backend was detected
- `prompts/`                   ← see "Prompts" below
- `investigations/README.md`   ← from `templates/investigations-README.md`

**`ARCHITECTURE.md` — write it when there's architecture to describe.** Generate it for a
**multi-project workspace** (a UI plus a backend/service, or several apps), a monorepo, or any repo
with real structure (a data layer, background jobs, third-party integrations). **Skip it** for a
single small app whose shape is obvious from `REPOS.md` — say you skipped it and why; an empty
architecture doc is worse than none.

Ground every section in detected code:
- **The pieces + how they connect** — one row per runnable project, and a text diagram of the real
  request path (browser → UI → API → DB). No boxes you can't point at in the repo.
- **Request lifecycle** — trace ONE representative request end-to-end with `file:line` proof. This is
  the highest-value section; it's what a new dev and a future debugging session actually read.
- **Data** — engine, where the schema lives, the migration tool, the core entities.
- **Boundaries and rules** — the constraints that must not be broken, each with a *why*.
- **Known limits and risks** — the honest list (SPOFs, shortcuts, what breaks at 10×). Write
  "unknown" where it is; never invent confidence.
- **Key decisions** — short log; a consequential one belongs in a full ADR (`architecture` writes
  those to `docs/adr/`) — link, don't duplicate.
Mark anything you couldn't verify as `unverified` rather than guessing (`STYLE.md`).

**Prompts — generate from the repo, don't ship canned stack recipes.** Copy the generic ones,
then GENERATE repo-specific ones from the real code (per `templates/prompts/_generate-prompt.md`):
- `add-feature.md` — always copy (adapt to the repo's feature/folder convention).
- `production-readiness.md` — always copy (the pre-deploy gate; adjust items to the stack).
- `mobile-e2e-and-run.md` — copy ONLY if React Native / Expo / Playwright detected (stable tool
  knowledge — adb/xcrun/emulator/Playwright — not a per-repo guess).
- **For each recurring repo-specific pattern detected in Step 2** (a BFF/proxy layer, an
  SSR/hydration pattern, a query-hook convention, a navigation pattern, …), **generate** a grounded
  `prompts/<name>.md` from THIS repo's actual code — do NOT copy another project's recipe. Follow
  `_generate-prompt.md`. No such pattern → no recipe. Do not ship `_generate-prompt.md` itself into
  the target unless the user wants the meta-tool there.

**Mobile toolchain (include in CLAUDE.md/SETUP only when RN/Expo/E2E detected):** document as
commands the dev runs (never absolute paths — use the tools on PATH):
- **Metro / dev:** `npx expo start` (Expo) or `npx react-native start` + `run-android`/`run-ios`.
- **Android:** Android Studio + SDK, an **emulator** (`emulator -list-avds`, `emulator -avd <name>`),
  and **adb** (`adb devices`, `adb reverse tcp:8081 tcp:8081`, `adb logcat`).
- **iOS (macOS only):** Xcode + **simulators** via `xcrun simctl list devices`,
  `xcrun simctl boot <udid>`; CocoaPods (`npx pod-install`).
- **EAS** (if `eas.json`): `eas build` / `eas update` — note profiles.
- **E2E:** Playwright (`npx playwright test`) for web; Detox/Maestro for native if present.
Detect versions/paths from the machine at setup time; never bake in an SDK location.

**Ports & URLs — detect, then CONFIRM with the developer before writing.** The `## Ports & URLs`
block in `templates/CLAUDE.md` is the durable answer to "which port was this again" (`RUNTIME.md`).
Fill it from the repo — `vite.config.*` / `next.config.*` `--port` flags in package scripts,
`docker-compose*.yml` published ports, `PORT`-ish names in `.env.example` (names only, never values),
`launchSettings.json` for .NET — then **ask once** to confirm and to capture anything the code can't
know: a Cloudflare tunnel URL, which service is which, ports set outside the repo. One compact
question, pre-filled with what you found. If they skip it, write what you detected and mark the
unknowns `{{?}}` rather than guessing. Mark a quick tunnel's URL as changing per restart.

The shipped templates are **stack-neutral skeletons**. Keep the section STRUCTURE (rules → routing
→ stack → conventions → glossary → see-also); write content specific to what you detected. If a
section doesn't apply (e.g. server/client boundary on a pure SPA), omit it — no empty heading.

## Step 4 — Keep the workspace UNTRACKED by git (do this every time)

The workspace is personal AI tooling — it must **not** enter the target repo's git history and must
leave **zero footprint** in tracked files. Enforce via the repo's local exclude, which lives inside
`.git/` and is itself never committed:

1. Only if the target is inside a git repo (`git -C <target> rev-parse --git-dir` succeeds).
2. **Find the REAL exclude file — do not assume `<target>/.git/`.** If the target is a subfolder of
   a monorepo, the git root is higher up. Resolve it:
   - repo root: `git -C <target> rev-parse --show-toplevel`
   - exclude file: `<repo-root>/.git/info/exclude` (for worktrees use
     `git rev-parse --git-common-dir` + `/info/exclude`).
3. **Compute paths relative to the REPO ROOT, not the target.** If the workspace was written into
   `<repo-root>/<subdir>/`, prefix every pattern with `<subdir>/`. Anchor with a leading `/` so a
   same-named file elsewhere in the repo isn't caught. Append the **exact generated paths**
   (create/append; don't duplicate lines already present) — specific paths, NOT generic globs:
   ```
   # shipkit AI workspace (local, untracked)
   /<subdir-if-any>/CLAUDE.md
   /<subdir-if-any>/ARCHITECTURE.md
   /<subdir-if-any>/SETUP.md
   /<subdir-if-any>/.rgignore
   /<subdir-if-any>/code/REPOS.md
   /<subdir-if-any>/prompts/
   /<subdir-if-any>/investigations/
   /<subdir-if-any>/.claude/skills/
   ```
   (When the repo root IS the target, drop the `<subdir>/` prefix. Adjust the list to exactly what
   you created — e.g. drop `ARCHITECTURE.md` if you didn't write it.)
4. **Verify with proof:** `git -C <target> check-ignore -v CLAUDE.md` must print the exclude line,
   and `git -C <target> status --short` must NOT list the workspace files — while the repo's real
   changes stay visible (don't over-match and hide the user's work).
5. Do NOT touch the repo's tracked `.gitignore`, and do NOT set anything global — `.git/info/exclude`
   is per-repo and invisible.
4. Tell the user these files are intentionally git-ignored (local only); if they instead WANT to
   share the workspace with the team via the repo, they can remove the lines from
   `.git/info/exclude` and commit — but that's their explicit choice, not the default.

## Step 5 — Verify and report

- `Grep(pattern="\\{\\{", path="<target>")` must return nothing (no unfilled placeholders).
- Confirm every `file:line` you cited still exists.
- Confirm `git -C <target> status --short` does NOT list the workspace files (the exclude worked).
- Report: detected stack, files written, that they're git-ignored locally, any stale docs flagged,
  and any assumptions.
- Do NOT commit or push — leave that to the user.
