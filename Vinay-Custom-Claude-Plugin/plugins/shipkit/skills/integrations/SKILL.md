---
name: integrations
description: Wire a third-party SDK or service into a frontend/mobile app the safe, consistent way — Firebase, Supabase, Sentry, Datadog, Braze, analytics, auth, payments, push, feature flags, and the like. Carries the durable integration METHOD (secrets, init/teardown, error isolation, SSR/native boundaries, privacy) and fetches each vendor's CURRENT setup via learn. Use for "add Firebase/Supabase/Sentry/Braze/Datadog", "wire in analytics/push/crash reporting", "integrate <SDK>". Never hardcodes a vendor API from memory.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Integrations (wire a third-party SDK the safe way)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, blast radius, "should we add this
dep?"), `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, signal confidence), and
`${CLAUDE_PLUGIN_ROOT}/GIT.md` (**keys not values** — never commit or echo a secret). This skill is
the **method** for adding any external SDK/service; the **current API for a specific vendor changes
often**, so fetch that via `learn` (or the vendor's official docs) — never wire it from memory.

## Step 0 — Should we even add it? (senior gate)
Before integrating: what problem does this solve, is it already solved (don't add Sentry if a crash
reporter exists), what's the cost (bundle size, another vendor, privacy/data-sharing, lock-in,
maintenance)? A lighter option or "not yet" is a valid answer. State it.

## Step 1 — Detect the target & fetch the CURRENT vendor setup
- **Detect the stack** (per `VERSIONING.md`): web (React/Next), RN, or Expo — the install path
  differs sharply (Expo may need a config plugin + prebuild; Next needs client/server split; RN needs
  a native rebuild). Read `package.json`/`app.json` for what's already there.
- **Fetch the vendor's official, version-matched setup** via `learn`/WebFetch — install command, init
  API, required native config, the SDK version that matches this project's RN/Expo/React version. Say
  what you consulted + when. Don't assume last year's API.

## Step 2 — The integration method (applies to every SDK)
1. **Secrets & config — keys yes, values never.** Put keys in env (`.env.local` / EAS secrets / CI
   secrets), reference by **name** only. Distinguish **public/publishable** keys (client-safe:
   Firebase web config, Supabase anon key, Sentry DSN) from **server/secret** keys (service-role,
   admin, API secrets) that must **never** ship to the client bundle. Add names to `.env.example`
   (empty). Never commit or log a value (`GIT.md`).
2. **Initialize once, at the right boundary.** A single init module, imported early — not re-init per
   render/screen. **Web/Next:** respect the client/server split — client-only SDKs go behind
   `"use client"` / dynamic import; server SDKs never leak to the client. **Expo/RN:** config plugin +
   `prebuild` if it touches native; a JS-only SDK doesn't need a rebuild (see `expo`).
3. **Isolate failures — the SDK must not crash the app.** Wrap init/calls so a vendor outage or a bad
   key degrades gracefully (analytics/crash tools especially: they are *observers*, never load-bearing).
   No silent empty catch — log the failure (per ENGINEERING.md), fall back, keep the app running.
4. **Respect privacy & consent.** Analytics/attribution/session-replay (Braze, Datadog RUM, Sentry
   replay) capture user data — gate on consent where required (GDPR/CCPA/regional), scrub PII from
   logs/breadcrumbs, and mask sensitive fields. Tie to the `compliance` skill for regulated apps.
5. **Environment & region.** Separate dev/staging/prod projects/keys. Many vendors are **region-pinned**
   (EU vs US data centers — Sentry, Datadog, Firebase, Supabase); pick the region that fits data-residency
   rules (see `compliance`/`i18n`). Wrong region = a compliance problem, not just latency.
6. **Teardown & SSR-safety.** Clean up listeners/subscriptions on unmount; guard browser-only APIs so
   they don't run during SSR/build.

## Step 3 — Verify it actually works (don't assume)
Trigger a real event and confirm it lands in the vendor dashboard (a test crash → Sentry, an event →
analytics, a push → device). For native changes, confirm on a real build, not just Metro. State how
you verified, or mark `Needs-validation` if you couldn't reach the dashboard.

## Vendor quick-map (fetch the specifics; this is just where each fits)
- **Firebase** — auth/Firestore/FCM/analytics/remote-config; web SDK vs RN (`@react-native-firebase`,
  native config files `google-services.json`/`GoogleService-Info.plist`). Region-pinned Firestore.
- **Supabase** — Postgres + auth + realtime + storage; anon key (client) vs service-role (server-only).
  Row-Level Security is the real authz boundary — verify RLS, don't rely on client filtering.
- **Sentry** — errors + performance + (opt) session replay; DSN is publishable; scrub PII; sourcemaps
  upload in CI; RN/Expo need the config plugin. EU vs US region.
- **Datadog** — RUM/logs/APM; client token vs API key (server); heavy on data volume/cost — sample.
- **Braze** — engagement/push/in-app messaging; consent-gated; SDK + push credentials per platform.
- **Others (Stripe, Segment, LaunchDarkly, PostHog, Amplitude, RevenueCat, etc.)** — same method:
  public vs secret key, init-once, isolate, consent, region. Fetch the current API via `learn`.

## Guardrails
- **Never wire a vendor API from memory** — fetch the current, version-matched setup. Mark unverified bits.
- **Secret values never leave the vault** — names in code/`.env.example`, values in env/secrets only.
- **Observability SDKs are never load-bearing** — the app runs if they fail.
- **Region & consent are compliance surface** — for regulated/healthcare apps, route to `compliance`.
- **A native SDK needs a rebuild** (Expo/RN) — say so; don't imply an OTA update ships native code (`expo`).
- Advisory: propose the integration + its tradeoffs; confirm before adding a dependency or writing keys.
