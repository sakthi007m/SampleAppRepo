---
name: nextjs
description: Next.js (App Router) reference — Server vs Client Components, the "use client" boundary, data fetching & caching, Server Actions, rendering/streaming, route conventions. Use when building/reviewing Next.js code or debugging SSR/hydration/caching. Detects the installed Next major first — caching defaults and APIs changed a lot across versions.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# Next.js (App Router) — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`.
**First, run `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`** — detect `next` from `package.json`/lockfile
and read enabled flags in `next.config.*`. Caching behaviour **differs sharply by major version**,
so a mismatched answer is actively wrong. Baseline **current as of 2026-07**; detected version wins.

## Baseline (as of 2026-07): Next.js 16
- App Router is the default. **Turbopack is the default bundler** (opt out: `next build --webpack`).
- Node 20.9+, TypeScript 5.1+.

## Server vs Client Components
- **Layouts and pages are Server Components by default** — can be `async` and `await` data directly;
  can query DBs/ORMs (credentials never reach the client).
- **`"use client"`** marks a file (and everything it imports / directly renders) as client. Needed
  for `useState`/effects, event handlers, browser APIs, Context. Don't repeat it downstream.
- **Interleave** by passing Server Components as `children`/props into Client Components (e.g. a
  server `<Cart>` inside a client `<Modal>`). Context providers are Client Components wrapping
  `{children}`, kept as deep as possible.
- Only `NEXT_PUBLIC_`-prefixed env vars reach the client. Use `server-only` / `client-only`
  packages to fail-fast on a wrong-environment import.

## Data fetching & caching — VERSION-SENSITIVE, detect first
- **Next 16 baseline: `fetch` is NOT cached by default**, and is dynamic by default. Caching is
  opt-in via the **`use cache`** directive (compiler generates cache keys); wrap dynamic bits in
  `<Suspense>`. **Earlier majors cached `fetch` by default** — on 13/14 the opposite is true. This
  is the #1 reason to detect the version before answering.
- Cache mutation APIs (Next 16): `revalidateTag(tag, profile)` **requires** a `cacheLife` profile
  as the 2nd arg (`'max'` common); `updateTag(tag)` (Server-Actions-only, read-your-writes);
  `refresh()` (Server-Actions-only, uncached data). Single-arg `revalidateTag` is deprecated.
- Client fetching: `use(promise)` from a Server Component under `<Suspense>`, or SWR/TanStack Query.
- **Server Actions** for mutations (`"use server"`), wired to `<form action={fn}>` +
  `useActionState`/`useFormStatus`.

## Rendering & routing
- Streaming via `loading.js` (auto-Suspense per segment) or manual `<Suspense>`. A layout doing
  uncached access (`cookies()`, `headers()`, uncached fetch) won't fall back to same-segment
  `loading.js` — give it its own Suspense boundary.
- **Async request APIs (Next 15+):** `params`, `searchParams`, `cookies()`, `headers()`,
  `draftMode()` are **async — you must `await` them**. Detect the major: trips up older code.
- PPR: in Next 16 delivered via **Cache Components** (`cacheComponents: true`); the old
  `experimental.ppr` flag/export was removed.
- Conventions: `layout`/`page`/`loading`/`error`, `default.js` per parallel-route slot, Metadata
  API, route handlers under `app/api`.

## Recent changes to flag (Next 16)
`middleware.ts` → **`proxy.ts`** (Node runtime); `next lint` removed (use ESLint/Biome directly);
`images.domains` → `remotePatterns`; `next/legacy/image` deprecated. Re-check against the detected
version — on ≤15, most don't apply.

## Verify
`npm run build` (surfaces server/client boundary + async-API errors), then exercise the real route.
Watch for hydration mismatches and "used client hook in a server component" errors.
