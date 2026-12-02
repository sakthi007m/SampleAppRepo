# {{PROJECT_NAME}} AI Workspace

<!-- SKELETON: the scaffold-workspace skill fills every {{...}} from what it detects in the repo.
     Keep the section order (rules → routing → stack → conventions → glossary → see-also).
     Delete sections that don't apply to the detected stack (marked "OMIT IF ..."). -->

{{ONE_PARAGRAPH: what this app is, who uses it, and the dominant stack — e.g.
"A {{FRAMEWORK}} app ({{web|mobile|both}}) for {{DOMAIN}}."}}

> This CLAUDE.md is loaded every session. Read **Core rules** and **Routing** every time.
> Everything under **See also** is read-on-demand — do not load it unless the task needs it.

---

## Project context
<!-- Orientation the code/git can't tell you. Keep it current — stale context is worse than none.
     One line each; delete a line rather than let it go stale. -->
- **Who it's for:** {{USERS: end users / internal team / client — and who owns decisions}}
- **Goal now:** {{CURRENT_FOCUS: the active goal/milestone, not the whole roadmap}}
- **Key decisions:** {{DECISIONS: choices already made + one-line why (link ADR/investigations if any)}}
- **Constraints:** {{CONSTRAINTS: deadlines, must-use/avoid tech, compliance, perf/budget limits}}
- **Next / open:** {{NEXT: what's next or unresolved — the thing to pick up}}

## Core rules

Apply everywhere in this workspace.

- **Engineering mindset (Principal-level).** Before non-trivial code: understand the problem →
  list assumptions → first principles → architecture/dependencies → root-cause → cross-cutting
  concerns (security, reliability, maintainability, scalability, performance) → tradeoffs →
  propose 2–3 solutions → choose one with reasoning → implement → testing strategy → monitoring.
  Ask "should we build this?", not just "can we?". Apply the right named practice for the moment
  (RCA, 5 Whys, Inversion, DDD, TDD/BDD, threat modeling, ADRs, observability, postmortems, …).
  For a bug/change run the **OODA loop** (Observe → Orient → Decide → Act → Verify). For a live
  **production incident, restore first**: Mitigate → Restore → Investigate → Prevent (never
  investigate while users are down). Reason deeply; keep output terse.
- **Context first, never guess.** Don't assume a requirement, API shape, or data meaning — confirm
  it from code/docs/the user. Keep solutions understandable to developers (clear names, a one-line
  "why" on non-obvious choices). Understandable-and-boring beats clever-and-opaque.
- **Read-only by default.** Most questions are investigative. Do not edit files, run mutating
  git commands, or push branches unless the user explicitly asks. If unsure, ask — and remember
  the answer for the session.
- **Secrets stay put.** {{SECRET_FILES e.g. `.env.local`}} hold real values. Never print, copy,
  commit, or paste them. {{`.env.example`}} (placeholders) is the safe reference.
- **Never touch generated / vendored dirs:** {{GENERATED_DIRS e.g. node_modules, .next, dist,
  build, coverage, android/app/build, ios/Pods}}. Don't edit and don't grep them (see `.rgignore`).
- **Confirm before shared-state actions:** pushing branches, opening PRs ({{GIT_HOST}}), releases
  ({{EAS / store submit if mobile}}) — confirm first.
<!-- OMIT IF NOT NEXT.JS: -->
- **Server/client boundary is a hard rule** — see **The server/client boundary** below.

---

## Git & commits (client/project work)

- Commit only when asked; never push / force-push / open a PR without explicit go-ahead. On the
  default branch, branch first.
- **No AI / co-author / "generated with" trailers.** Commits read as a developer wrote them.
- **Never commit secrets** ({{SECRET_FILES}}, tokens, keys, client data) or generated dirs. Check
  the diff yourself — don't rely only on tooling.
- **Message = short, crisp, bullets, framed by project value** (what it enables), not a narration
  of what was solved. Subject ≤ ~50 chars, `{{TYPE prefix if repo uses one}}`. Add the ticket ref
  when given ({{TICKET_FORMAT e.g. `ABC-123`}}); add `Refs: <ticket>` as a trailer. Don't invent
  tickets. 1–4 bullets — if it needs more, split the commit.
- Match the repo's existing convention — read `git log --oneline -20` if unsure.

---

## Routing: is this a read or a write? which layer?

Decide before answering.

1. **Investigation / Q&A** → read-only. Trace code, explain, cite `file:line`. Don't edit.
2. **A change** → follow the matching convention in **Conventions** and any matching file in
   `prompts/`. Confirm scope first if it's large.
3. **{{STACK-SPECIFIC ROUTE e.g. "trace into the backend" / "native vs JS layer"}}**.

---

## The stack

| Layer | Tech |
|---|---|
| Framework | {{FRAMEWORK + version}} |
| Language | {{TypeScript/JS}}, path alias {{`@/*` → `src/*` if any}} |
| Navigation / routing | {{App Router / React Navigation / Expo Router / react-router}} |
| Server state | {{TanStack Query / SWR / Apollo / none}} |
| Client state | {{Redux Toolkit / Zustand / Context / none}} |
| Styling | {{Tailwind / NativeWind / styled-components / CSS Modules}} |
| Auth | {{mechanism}} |
| Testing / E2E | {{jest/vitest + testing-library; Playwright/Detox/Maestro}} |

Dev commands (run from {{APP_DIR}}):
```bash
{{DEV_COMMANDS e.g.
npm run dev            # or: npx expo start / npx react-native start
npm run build
npm run lint
npm test}}
```

## Ports & URLs
<!-- Confirmed with the developer once; keep current. Long-running commands (dev server, compose,
     tunnels) run in a VISIBLE terminal — never captured where the logs can't be re-read. -->

| what | local | tunnel | notes |
|---|---|---|---|
| {{web}} | {{http://localhost:5173}} | {{—}} | {{vite dev server}} |
| {{api}} | {{http://localhost:3001}} | {{— or the cloudflare URL}} | {{needed for webhooks}} |
| {{db}} | {{localhost:5432}} | {{—}} | {{docker compose}} |

- **Localhost first.** Nothing here targets production. A key in `.env` is not permission to run
  against the service behind it — confirm before any non-local command.
- {{TUNNEL_NOTE: if a Cloudflare quick tunnel is used, the URL changes on every restart — re-check
  it rather than trusting the value above. A named tunnel's hostname is stable.}}

<!-- OMIT IF NOT MOBILE (RN/Expo): -->
### Mobile run & debug toolchain
```bash
# Android — emulator + adb (tools must be on PATH; no hardcoded SDK path)
emulator -list-avds
emulator -avd {{AVD_NAME}}
adb devices
adb reverse tcp:8081 tcp:8081     # let a physical device reach Metro
adb logcat

# iOS (macOS only) — simulators via xcrun
xcrun simctl list devices
xcrun simctl boot "{{SIMULATOR_NAME}}"
npx pod-install                   # if bare RN / has ios/Podfile

# EAS (if eas.json present)
eas build --profile {{PROFILE}}
```

---

<!-- OMIT IF NOT NEXT.JS — the data-flow + server/client sections: -->
## The data flow

{{Describe how the app fetches data, with file:line proof — e.g. a BFF proxy layer, a query-hooks
folder, a fetch wrapper. Keep it to the pattern a dev must follow.}}

## The server/client boundary (hard rule)

{{List the server-only modules and the rule: they must never be imported into client code.
Include only if the stack has an RSC / server-only boundary.}}

---

## Conventions

{{The real, grepped patterns a change must follow — feature folders, data layer, naming, route
definitions. Cite file:line. This is the heart of the doc; be specific, not generic.}}

<!-- OMIT IF NOT MOBILE: -->
### Mobile-specific
- Platform-split files: {{`*.ios.tsx` / `*.android.tsx` usage, if any}}.
- Native changes ({{`android/`, `ios/`}}) require a rebuild, not a Metro reload — call this out.
- Navigation: {{the navigator structure and where routes/screens are registered}}.

---

## Glossary

{{Domain terms, feature→folder map, key enums/constants, abbreviations. Stops Claude guessing
names. Table form works well.}}

---

## See also (read on demand — NOT loaded by default)
- `code/REPOS.md` — folder / layer {{/ monorepo}} index.
<!-- List the prompts that actually exist for THIS repo (generic + any generated for its patterns): -->
- `prompts/add-feature.md` — add a feature the repo's way.
- `prompts/production-readiness.md` — pre-deploy gate.
{{- one line per prompt GENERATED from this repo's patterns, e.g. `prompts/<pattern>.md` }}
{{- `prompts/mobile-e2e-and-run.md` — only if RN/Expo/Playwright }}
- `investigations/` — saved research / debugging write-ups (dated Markdown).
- `SETUP.md` — one-time setup + day-to-day usage.

## Saving work
- **Investigations:** when asked to save research, create `investigations/YYYY-MM-DD-slug.md`
  starting with the date and what was asked, citing `file:line`.
- **New reusable workflows:** if a task is a repeatable pattern, save it as a new `prompts/*.md`
  and add it to **See also**.
