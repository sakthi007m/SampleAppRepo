---
name: state-data
description: State, data-fetching, and forms reference — server-vs-client-state split, TanStack Query/SWR (server), Zustand/Redux Toolkit/Context (client), React Hook Form + Zod (forms), and when to use which. Use for "how to manage state", "which state library", "data fetching pattern", "form validation". Detects what's installed first.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# State & data — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles: pick the tool from the data's
nature, not habit) and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. **Detect what the repo already uses first**
(per `VERSIONING.md`): grep `package.json` for `@tanstack/react-query`/`swr`, `zustand`/`@reduxjs/
toolkit`/`jotai`, `react-hook-form`, `zod`/`yup`. Match the repo's existing choice; propose a change
only with a real reason.

## The core distinction (get this right and most decisions fall out)
**Server state ≠ client state.** They have different needs; don't manage them with the same tool.
- **Server state** — data you fetch/cache that lives on a backend (lists, entities, user data). It's
  async, shared, can go stale, needs caching/refetch/dedupe. → a **data-fetching cache**, not Redux.
- **Client state** — UI-only state the server never owns (modal open, active tab, form draft, theme).
  Synchronous, local-ish. → a **client-state tool** (often just `useState`/`useReducer`).
The classic mistake: putting fetched data in Redux and hand-writing loading/error/caching. Don't.

## Server state — TanStack Query (or SWR)
- **TanStack Query** (React Query v5) — the default: caching, background refetch, dedupe, mutations +
  invalidation, pagination/infinite. Key by a stable `queryKey`; invalidate on mutation.
- **SWR** — lighter, great for simpler read-heavy cases; similar stale-while-revalidate model.
- **Next.js App Router** — Server Components + `fetch` caching cover much server state without a
  client library; reach for Query on the client for interactive/mutating data. See the `nextjs` skill.
- Don't duplicate server data into client state — read it from the cache where you need it.

## Client state — smallest tool that fits
- **Local first** — `useState`/`useReducer` + composition. Lift only as far as needed.
- **Shared, low-ceremony** — **Zustand** (tiny, hook-based, selector-driven; avoids Context re-render
  storms) or **Jotai** (atomic). Great default for global UI state.
- **Large/complex app** — **Redux Toolkit** (RTK) when you need strict structure, devtools, middleware,
  time-travel — and the team knows it. Don't reach for it by reflex; it's often more than needed.
- **Context** — good for low-frequency, rarely-changing values (theme, locale, current user). NOT for
  high-frequency updates (every consumer re-renders) — use a store with selectors instead.

## Forms — React Hook Form + a schema
- **React Hook Form** — uncontrolled by default → minimal re-renders, scales to big forms. Prefer it
  over hand-rolled controlled-input state.
- **Schema validation** — **Zod** (TS-first, infer the type from the schema — one source of truth for
  validation + types) via `@hookform/resolvers`. Validate the same schema on the server too (never
  trust client validation for security — see `security-reviewer`).

## Choosing (the decision, in one line each)
- Fetched from an API? → server-state cache (Query/SWR), never manual Redux.
- UI-only, one component? → `useState`. Shared across components? → Zustand/Jotai. Huge + structured? → RTK.
- A form? → RHF + Zod.
Prefer boring and already-in-the-repo over introducing a new lib (YAGNI, maintainability).

## Before you advise
Detect the installed libraries and their versions; match guidance to them (Query v5 API ≠ v4 —
`VERSIONING.md`). Confirm a version-specific API against current docs rather than asserting.
