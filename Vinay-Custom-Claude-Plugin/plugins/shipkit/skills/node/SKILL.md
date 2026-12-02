---
name: node
description: Server-side JavaScript/TypeScript — Express, NestJS, Fastify, plain Node. Event loop blocking, async errors and unhandled rejections, middleware order, streams and backpressure, memory leaks, ESM vs CommonJS, clustering and worker threads, graceful shutdown, workspaces, config and logging. Auto-applies to any Node service. Use for "the API hangs", "unhandled rejection", "middleware isn't running", "memory keeps growing", "set up Express/Nest", "why is this slow". Detects Node version, module system, and framework first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Node.js (server-side JavaScript & TypeScript)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, root-cause, comment + verify rules),
`${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English), and `${CLAUDE_PLUGIN_ROOT}/RUNTIME.md` (a
dev server or watcher goes in a **visible terminal**; localhost-first). This skill carries the
**durable method** — the runtime model, the traps, and the patterns that don't change. For
**framework specifics** (a NestJS decorator's current options, an Express 5 behaviour change, a
Fastify plugin's API), route to `learn` — never assert them from memory. **Method here; current facts
via `learn`.**

Pairs with `backend` (API contract, auth, caching — the language-neutral method), `database` (the
data layer), `testing` (the pyramid), `docker` (containerizing it), and `infra` (where it runs).
The division: **`backend` decides *what* the API should be; `node` decides *how* it behaves on this
runtime.**

## When this applies (auto-trigger)
Apply automatically whenever the work touches server-side JS/TS. Detect via any of:
`package.json` with `express` / `@nestjs/*` / `fastify` / `koa` / `hapi` · a `server.*` / `app.*` /
`main.*` entry · `bin/www` · a `Procfile` or `Dockerfile` running `node` · `.mjs`/`.cjs` files ·
`tsconfig.json` alongside a server entry.

**Not this skill:** a React/Next/Vite app's build tooling (that's `react-web`/`nextjs` — Node is just
the toolchain there). This is for **Node as the runtime serving requests or doing work**.

## Step 0 — Detect before advising (never guess these three)
| What | Where it lives | Why it changes the answer |
|---|---|---|
| **Node version** | `.nvmrc`, `engines.node`, `package.json`, `Dockerfile`, `node -v` | Fetch/test-runner/ESM behaviour differ sharply by major |
| **Module system** | `"type"` in `package.json`, `.mjs`/`.cjs`, `tsconfig` `module` | ESM vs CommonJS changes imports, `__dirname`, mocking, top-level await |
| **Framework + major** | `package.json` deps | Express 4 vs 5 changed async error handling; Nest and Fastify differ fundamentally |

Also note: package manager (lockfile), TypeScript or not, and whether it's one service or a
workspace. **State what you detected in one line**, then advise for *that*.

## The runtime model — one thread, and what that costs
Almost every Node bug that isn't a logic bug traces back to this: **your JavaScript runs on one
thread.** I/O is async and cheap; CPU work is not.

- **Blocking the event loop blocks every request, for everyone.** A 200 ms synchronous loop is 200 ms
  of total unavailability, not a slow request. Common culprits: large `JSON.parse`/`stringify`,
  `crypto` sync calls, `fs.*Sync`, big array sorts/maps, regex backtracking, template rendering.
- **Fix by moving the work, not by optimizing in place:** a worker thread (CPU-bound, same process),
  a queue + separate worker (heavy or slow — see `backend`), streaming instead of buffering, or
  caching the result.
- **`async` does NOT mean parallel or non-blocking.** An `async` function with a synchronous CPU loop
  inside blocks exactly as hard. `await` only yields at real I/O.
- **Diagnose, don't guess** (`ENGINEERING.md`): event-loop lag is measurable — `perf_hooks`
  `monitorEventLoopDelay`, or the framework's metrics. Rising lag under load = blocking, not slow I/O.

## Async errors — where Node services actually die
The single largest source of production incidents in Node. Get these right before anything else.

- **A rejected promise nobody caught kills the process** (modern Node's default). Every async path
  needs a catch — including inside event handlers, `setTimeout`, and `map` bodies you never `await`.
- **`try/catch` does not catch async errors thrown in a callback** — only in `await`ed code. A throw
  inside a non-awaited promise escapes the surrounding `try` entirely.
- **Express 4 does not forward async errors** — a rejected promise in an `async` handler never reaches
  the error middleware; the request hangs until timeout. Either wrap handlers (`asyncHandler`) or use
  a framework that handles it (Express 5, Nest, Fastify). **Verify which is installed** before advising.
- **`Promise.all` fails fast and loses the rest** — one rejection abandons the other results (though
  the work continues). Use `Promise.allSettled` when partial success matters.
- **Always register `unhandledRejection` and `uncaughtException`** — log with context, then exit
  deliberately. A process in an unknown state should die and restart, not limp on.
- **Errors must keep their cause.** Re-throwing a bare `new Error("failed")` destroys the stack —
  use `{ cause }` or an error type that carries it. A stack trace that stops at your wrapper is
  a debugging dead end.

## Middleware order — the trap that looks like a bug
Middleware is a **sequence**, not a set. Order is behaviour.

- **Registration order is execution order.** Auth registered after the route it protects does nothing
  — the route already responded. This looks like "auth is broken"; it's placement.
- **Error middleware goes last**, and in Express takes **four** arguments (`err, req, res, next`) —
  three arguments makes it a normal middleware that silently never runs as an error handler.
- **Body parsing must precede any handler reading `req.body`** — otherwise it's `undefined`, which
  reads like a client bug.
- **Anything not calling `next()` (or sending a response) hangs the request** — no error, just a
  timeout. When a request hangs with no log, suspect a middleware that forgot `next()`.
- **Route matching is first-match** — a broad `/:id` registered before `/health` swallows it.
- Nest and Fastify use different composition (guards/interceptors/pipes; hooks/plugins with
  encapsulation) — same principle, different names. Confirm the framework before naming the mechanism.

## Streams & backpressure — for anything large
Reading a large file or response into memory works until the file grows or traffic doubles.

- **Stream instead of buffering** for uploads, downloads, exports, and proxying. Memory then stays
  flat regardless of size.
- **Respect backpressure** — a fast producer with a slow consumer grows memory unboundedly. Use
  `pipeline()` (it propagates errors *and* cleans up); avoid manual `.pipe()` chains, which leak on error.
- **Never mix streaming with a full in-memory transform** in the middle — that reintroduces the
  buffering you removed.

## Memory & leaks — the boring causes
Memory that only ever grows, in order of likelihood:
- **Listeners added per request, never removed** — `EventEmitter` grows forever. The "max listeners
  exceeded" warning is a leak signal, not noise.
- **A module-scope `Map`/array used as a cache with no eviction** — unbounded by construction. Use a
  TTL/size-bounded cache, or Redis.
- **Closures capturing large objects** held by a long-lived timer or handler.
- **Not clearing `setInterval`** on shutdown or on the object's disposal.
Diagnose with heap snapshots (`--inspect`, or `--heapsnapshot-signal`) and compare two under load —
**don't guess which one it is** (`ENGINEERING.md`).

## Config, secrets, and environment
- **Read config once at startup, validate it, and fail fast** if something required is missing — a
  service that boots and then 500s on first request is worse than one that refuses to start.
- **Never scatter `process.env.X` through the codebase** — one config module, typed/validated, used
  everywhere. Makes the required set discoverable and testable.
- **Key names only, never values** (`GIT.md`). Document what the service needs; never print it.
- `NODE_ENV=production` changes framework behaviour (caching, error verbosity) — confirm it's set in
  production containers; its absence is a common silent performance loss.

## Graceful shutdown — required, not optional, anywhere it's orchestrated
Under Docker/K8s/PM2 a container gets `SIGTERM` and then a hard kill. Without handling:
in-flight requests are cut, DB connections leak, queue jobs are lost mid-processing.
- Handle `SIGTERM`/`SIGINT` → stop accepting new work → finish in-flight (with a timeout) → close
  DB/queue connections → exit.
- **Health/readiness must flip to "not ready" first**, so the load balancer stops routing before the
  server stops accepting. Skipping this causes the errors people blame on deploys.

## Performance — in the order that actually pays
Measure first (`ENGINEERING.md`); these are the usual findings, biggest first:
1. **N+1 database queries** — almost always the top cost in a slow endpoint (`database`).
2. **Blocking the event loop** (above) — shows as *everything* getting slow together.
3. **No connection pooling / a pool too small** — requests queue invisibly (`database`).
4. **Missing cache on a hot, rarely-changing read** (`backend` — a correctness decision too).
5. **Serializing huge payloads** — paginate; don't return 10k rows because the ORM can.
6. **Only then** micro-optimizations. Clustering/worker threads scale CPU, but fix blocking first —
   clustering a blocking service just multiplies the problem.

## TypeScript on the server (when present)
- **Type the boundaries** — request bodies, config, and external responses. Internal inference is fine;
  unvalidated external data typed as an interface is a **lie the compiler can't catch**. Validate at
  the edge (zod/class-validator/TypeBox), then trust it inward.
- `any` on an API boundary defeats the purpose — it silently disables every downstream check.
- Build/run choice (tsc, tsx, ts-node, SWC, bundler) changes source maps and startup — match what the
  repo uses; don't introduce a second toolchain.

## Monorepo / workspaces (when present)
- Detect the tool (npm/pnpm/yarn workspaces, Turborepo, Nx) and follow it — don't add another.
- **Shared types between a Node API and its frontend belong in a shared package**, not copy-pasted
  (`api-tooling` can generate them from a spec instead — better, since it can't drift).
- Install at the workspace root; a nested `node_modules` from a stray install causes duplicate-package
  bugs that are painful to diagnose.

## Guardrails
- **Detect Node version, module system, and framework first** (Step 0); advise for those. Express 4 vs
  5 and ESM vs CJS change the correct answer outright.
- **Never assert a framework's current API from memory** → `learn`, cite source + date, mark unverified
  claims `Needs-validation` (`VERSIONING.md`).
- **Long-running commands go in a visible terminal** — dev servers, watchers, `docker compose`
  (`RUNTIME.md`). Print the port as a clickable URL; never capture a server's logs in-tool.
- **Run the project's own checks after changes** — its lint, type check, and tests. Report the real
  output; never claim a pass you didn't run (`ENGINEERING.md`).
- **Ask before installing or changing the lockfile** — shared state.
- **Never output a secret value**; key names only (`GIT.md`).
- **Comments follow the plugin standard** — 1–2 lines, plain English, *why* not *what*, future-proof,
  and naming any cross-boundary coupling (`ENGINEERING.md`).
