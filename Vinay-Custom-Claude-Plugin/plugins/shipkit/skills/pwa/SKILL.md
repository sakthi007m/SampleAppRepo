---
name: pwa
description: Turn a web app into an installable, offline-capable Progressive Web App — the manifest and install experience, service worker lifecycle and caching strategies, offline and background sync, push notifications, storage and quotas, update flow without stranding users, iOS and Android differences, and the Lighthouse/PWA audit. Use for "make this a PWA", "add offline support", "installable app", "service worker caching", "add web push", "why won't it install". Detects the framework's existing PWA tooling first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# PWA (installable, offline-capable web apps)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` ("should we build this?", blast radius) and
`${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English). This skill carries the **durable method** —
the lifecycle, caching strategies, and the traps. For **current platform support** (what iOS allows
this year, a browser API's present status, a Workbox option), route to `learn` — PWA capabilities
differ sharply by platform and change every release. **Method here; current facts via `learn`.**
Pairs with `react-web`/`nextjs` (the app), `performance` (loading), `ui-ux` (offline states), and
`desktop` (the heavier native alternative).

## Step 0 — Detect what exists and what's actually needed
| Signal | Meaning |
|---|---|
| `manifest.json` / `manifest.webmanifest` | Manifest already present — check it, don't duplicate |
| `sw.js`, `service-worker.js`, `workbox-*` | Existing service worker — **read it before touching anything** |
| `vite-plugin-pwa`, `next-pwa`, `@angular/pwa` | Framework tooling — use it rather than hand-rolling |
| `next.config.*` / framework | Affects how the SW is generated and served |

**Then ask what they actually want**, because "make it a PWA" means different things:
installable icon? working offline? push notifications? faster repeat visits? Each has a different cost,
and **you rarely need all four**. Offline for a data-heavy app is a genuine architecture project, not
a config flag — say so.

## The honest framing
A PWA gets you **installability, offline capability, and push** with no app store, no signing, no
installers, and instant updates. Compared with `desktop` or a native app, that's an enormous saving.

What it does **not** get you: deep OS integration, unrestricted file system access, reliable
background execution, and — on iOS — several capabilities that exist elsewhere. **iOS support is the
deciding constraint for most products**; verify the current state via `learn` rather than assuming,
because it shifts yearly and regionally.

## Requirements to be installable
Three things, all required:
1. **Served over HTTPS** (localhost exempt for development).
2. **A valid web app manifest** with at minimum: `name`, `short_name`, `start_url`, `display`
   (`standalone` for an app-like window), `icons` including a large one (192px and 512px), plus
   `theme_color` and `background_color`.
3. **A registered service worker** — a fetch handler is generally expected; a no-op SW is not enough.

**Not installing?** Check in this order: HTTPS · manifest linked from the HTML and parsing without
errors · icons actually reachable at the declared paths · `start_url` in the service worker's scope ·
SW registered and activated. The browser devtools application panel names the exact failure — read it
rather than guessing.

**Maskable icons** matter: without a `maskable` purpose icon, Android crops your icon awkwardly. Test
against the platform's mask shapes.

## Service worker lifecycle — the thing that causes the confusing bugs
A service worker is a **proxy between the app and the network** with its own lifecycle, independent of
the page. Nearly every mysterious PWA bug is a lifecycle misunderstanding.

- **install → waiting → activate.** A new SW installs but **waits** while an old one still controls
  any open tab. Users see stale code until every tab closes — reloading is not enough.
- **`skipWaiting()` + `clients.claim()`** activate the new SW immediately — but they can swap the SW
  under a running page, so a lazily-loaded chunk from the old build 404s. Use them **with** a proper
  update prompt (below), not as a blind fix.
- **Scope** — a SW controls only its path and below. Serving `sw.js` from a subdirectory silently
  limits what it controls.
- **The first load is never controlled** by the service worker; it takes effect from the next
  navigation. Don't design a flow that assumes offline works on the very first visit.
- **Never cache the service worker file itself** with a long TTL, and never cache the HTML entry point
  indefinitely — that's how an app becomes permanently un-updatable for a user, with no remote fix.
  This is the single worst PWA failure mode: shipped, cached forever, unreachable.
- **Always ship a kill switch** — an SW version check that can unregister and clear caches. Without it,
  a bad SW is a bricked install you cannot recover remotely.

**Use Workbox (or the framework's plugin) rather than hand-writing a service worker.** The lifecycle
edge cases are numerous and already solved.

## Caching strategies — pick per resource type
| Strategy | Use for | Behavior |
|---|---|---|
| **Cache-first** | Hashed static assets (JS/CSS/fonts with a content hash in the filename) | Fast, never revalidates — safe **only** because a new build has a new filename |
| **Network-first** | HTML documents, anything that must be current | Fresh when online, cached fallback when not |
| **Stale-while-revalidate** | Avatars, non-critical API reads, icons | Instant from cache, updates in the background — best perceived speed, one-request-stale |
| **Network-only** | Mutations, auth, anything with a side effect | Never cache a POST/PUT/DELETE response |
| **Cache-only** | Precached app shell | Deterministic, offline-safe |

- **Precache the app shell** (the minimal HTML/CSS/JS to render a UI) so an offline launch shows your
  interface, not the browser's dinosaur.
- **Never cache authenticated responses in a shared cache**, and **clear caches on logout** — a cached
  API response served to the next user on a shared device is a real data leak (`backend`).
- **Set expiry and max-entry limits** on runtime caches or storage grows unbounded until evicted at the
  worst moment.
- **Version your caches** and delete old ones in `activate`, or every deploy leaves orphaned storage.

## Offline — design it, don't bolt it on
- **Decide what offline actually means here.** Read-only browsing of cached data is straightforward.
  **Offline writes are a distributed-systems problem** — queue, retry, conflict resolution, and a rule
  for what wins. Don't promise it casually (`architecture`).
- **Background Sync** retries queued mutations when connectivity returns — support varies by browser,
  so always keep a foreground retry path as the fallback.
- **Store structured offline data in IndexedDB**, not `localStorage` (synchronous, tiny, string-only,
  blocks the main thread).
- **Tell the user the truth in the UI** — an offline indicator, "showing data from 10:32", and queued
  actions marked as pending. Silent staleness destroys trust faster than a visible offline banner
  (`ui-ux` states).
- **`navigator.onLine` is unreliable** — it reports a network interface, not real connectivity. Treat
  a failed request as the real signal.

## Updates without stranding users
The default is confusing: users sit on old code and don't know why.
1. **Detect the waiting worker** (`registration.waiting`).
2. **Tell the user** — a small "A new version is available — Reload" prompt.
3. **On accept**, post `SKIP_WAITING` to the SW, then reload once `controllerchange` fires.
4. **Never reload without asking** mid-task — you'll destroy unsaved work.
- **Check for updates periodically** for long-lived sessions, not only on load.
- **Handle a chunk-load failure** (the classic symptom of a deploy while a tab is open) by prompting a
  reload rather than showing a broken screen.

## Push notifications
- **Requires user permission — ask at the right moment.** A permission prompt on first load is denied
  by most users, and **a denial is effectively permanent**; you don't get a second chance. Ask after
  the user does something that makes the value obvious.
- **Web Push** needs VAPID keys (the private key stays on the server), a subscription stored per user,
  and a backend to send (`backend`, `integrations`).
- **iOS requires the app to be installed to the home screen** before push works, and support has
  arrived only recently — verify the current state via `learn`.
- **Notifications must be useful.** Every irrelevant push trains a user to revoke permission.
- **Handle notification clicks** — focus an existing window if one is open rather than opening a
  duplicate.

## Storage and quotas
- **Storage is evictable.** Browsers clear it under pressure, and iOS evicts more aggressively —
  historically after a period of disuse. **Never treat browser storage as the only copy of user data.**
- **Request persistent storage** (`navigator.storage.persist()`) for genuinely offline-first apps, and
  handle refusal.
- **Monitor usage** (`navigator.storage.estimate()`) and prune. Hitting quota mid-write fails in ways
  most apps don't handle.

## Platform differences
- **iOS/Safari** is the constraint. Historically: installation only via the Share menu (no install
  prompt), aggressive storage eviction, and a lagging API set. Several gaps have narrowed recently —
  **check the current state via `learn` before promising a capability**, and test on a real device.
- **Android/Chrome** — the fullest support: install prompts, push, background sync, shortcuts.
- **Desktop browsers** — installable as windowed apps; consider window sizing and keyboard use
  (`desktop`, `ui-ux`).
- **Test the installed app, not just the tab.** Standalone mode has no browser chrome — no back button,
  no address bar. An app relying on browser back is broken once installed; provide in-app navigation.
  Also handle safe-area insets on notched devices.

## Auditing
- **Lighthouse** for the installability and best-practice checks — but treat it as a checklist, not a
  goal. A perfect score with a broken update flow is a worse app than an imperfect score with a working
  one.
- **Test the real scenarios**: airplane mode after a visit, a deploy while a tab is open, a cold
  install on a real phone, logout on a shared device, and storage near quota. These find what
  Lighthouse can't.
- Loading performance beyond caching → `performance`; offline UI states → `ui-ux`.

## Guardrails
- **Ask what they actually need** — installability, offline, push, or speed. Don't build all four by
  reflex; offline writes especially are a real project.
- **Never assert current platform support from memory** (especially iOS) → `learn`, cite source + date,
  mark unverified `Needs-validation`. Test on a real device before promising.
- **Never cache HTML or the service worker indefinitely** — always ship a kill switch. A permanently
  cached bad build cannot be fixed remotely.
- **Never cache authenticated responses in a shared cache; clear caches on logout.**
- **Never reload the page without user consent.**
- **Use the framework's PWA plugin/Workbox** rather than hand-writing a service worker.
- **Read an existing service worker fully before changing it** — a careless edit can strand every
  installed user.
- **Verify** — build, run the audit, and test offline behavior; report the real result
  (`ENGINEERING.md` auto-verify).
