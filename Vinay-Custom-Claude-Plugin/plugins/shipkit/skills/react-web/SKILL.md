---
name: react-web
description: Modern React on the web — hooks, Server Components, React Compiler, Vite SPAs, react-router, TanStack Query. Use when writing/reviewing React web components, choosing data-fetching/routing, or debugging re-renders/hooks. NOT for React Native (use react-native) or Next.js (use nextjs).
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# React (web) — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`.
**First, run `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`** — detect the project's
`react` / `vite` / `react-router` / `@tanstack/react-query` versions from `package.json` + lockfile
before version-specific advice. Facts below are a **baseline, current as of 2026-07**; detected version wins.

## Baseline (as of 2026-07)
- **React 19.2**, **React Compiler v1.0 stable** (Oct 2025), **Vite 8** (Rolldown bundler; CRA
  deprecated), **React Router v8** (ESM-only), **TanStack Query React v5** (v6 is Svelte/Solid only
  — do not assume v6 for React).

## Core React guidance
- **Purity.** Components and hooks must be pure and idempotent — no side effects during render, no
  mutating props/state/hook return values, no mutating values after passing them to JSX. Enforce
  with `StrictMode` + `eslint-plugin-react-hooks`.
- **Rules of Hooks.** Top level only — never in conditions, loops, or nested functions; only from
  components or custom hooks.
- **Don't overuse Effects.** "If you're not synchronizing with an external system, you probably
  don't need an Effect." Derive during render; use event handlers for user actions; don't chain
  state updates via an Effect. (react.dev/learn/you-might-not-need-an-effect)
- **React Compiler (v1.0+).** If enabled, it auto-memoizes — **stop hand-writing most `useMemo`/
  `useCallback`/`React.memo`.** If NOT enabled (check build config), keep manual memoization
  where profiling shows it matters. Detect before advising either way.
- **`use(promise)`** — read a promise/context during render; suspends until resolved. The idiom for
  streaming server data into a component wrapped in `<Suspense>`.
- **Actions & forms (React 19):** `useActionState` (action state + pending), `useFormStatus` (child
  of a `<form>` reads its submit status), `useOptimistic` (optimistic UI), `useTransition`
  (non-blocking updates). Prefer these over ad-hoc loading/error state for form flows.

## SPA (Vite)
- Scaffold: `npm create vite@latest <app> -- --template react-ts`. Node 20.19+/22.12+.
- **Routing:** react-router — v8 is **ESM-only** (min Node 22.22, React 19.2). Three modes:
  framework / data / declarative. Verify installed major before quoting API.
- **Server state:** TanStack Query v5 (`@tanstack/react-query`) — queries/mutations, cache keys,
  `staleTime`. Don't reinvent caching in `useEffect`.

## Common review flags
- Re-render storms → usually a new object/array/fn identity passed as a prop each render (or Context
  value not memoized). Compiler on handles most; without it, stabilize the ref.
- Data-fetching-in-`useEffect` where a query lib or Server Component would be correct.
- Calling a component as a function `C()` instead of rendering `<C />`.

## Verify
Point to the real command: `npm run build`, `npm run lint`, tests, and exercise the actual route
(Playwright if present). Don't declare done on a typecheck alone (per `ENGINEERING.md`).
