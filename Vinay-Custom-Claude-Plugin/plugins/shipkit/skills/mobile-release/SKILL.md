---
name: mobile-release
description: Reference for shipping an app to the App Store / Google Play — and beyond, to TV (tvOS/Android TV), desktop (Electron/Tauri/Catalyst), and kiosk (MDM/managed) targets. Covers store-console workflows, testing tracks (internal/closed/open/TestFlight), pre-registration/pre-order, staged rollout, submission requirements (privacy, signing, target SDK), and the credentials CI needs. Use for a store release, a TV/desktop/kiosk release, pre-register/launch-day, or wiring submission into CI. Rules change often — verify current requirements.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# Mobile release (App Store + Play Store) — reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md`, `${CLAUDE_PLUGIN_ROOT}/STYLE.md`, and
`${CLAUDE_PLUGIN_ROOT}/GIT.md` (store credentials are secrets — never commit them).

**Store requirements move fast and are living pages** — numbers below are a **baseline current
as of 2026-07**. Per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`, treat any date-stamped requirement
(min SDK, target API level, tester counts) as **needing a fresh check** against the official page
before relying on it. Detect the project's current targets from `app.json`/`build.gradle`/`ios/`
first. For the Expo path (`eas submit`), see the `expo` skill.

## Apple App Store

**Workflow:** register a Bundle ID → create the app record in App Store Connect → upload a build →
TestFlight → submit for review.
- **TestFlight:** internal testing = up to 100 team testers, **no review**, immediate. External =
  up to 10,000 testers; the **first** external build needs TestFlight Beta App Review.
- **Requirements (verify — dated):**
  - **Min SDK: iOS 26 SDK / Xcode 26**, effective ~Apr 28 2026 (was iOS 18 / Xcode 16). Drives
    the EAS Build image / Xcode version you need. **Re-check the current requirement.**
  - **App Privacy "nutrition label"** — required; declare data collected + purposes, **including
    third-party SDKs** (RN analytics/ads libs count).
  - **Encryption:** `ITSAppUsesNonExemptEncryption` — `false` for standard HTTPS/TLS (most apps;
    Expo: `ios.config.usesNonExemptEncryption: false`); `true` only for custom crypto (then export
    docs).
  - **Screenshots** simplified — one iPhone (6.9"/6.5") + one iPad (13"); others auto-scaled.
- **Signing / CI:** Apple Distribution cert + App Store provisioning profile. For CI use an **App
  Store Connect API key** (Issuer ID + Key ID + `.p8`) — now also covers provisioning APIs; the
  modern replacement for Apple-ID/2FA in CI.
- **Common rejections:** Guideline **2.1** (crashes/incompleteness/backend not live), **4.3** (spam
  / template-clone apps — a real risk for white-label RN apps), privacy-label mismatch or missing
  `NS*UsageDescription` purpose strings.

## Google Play Store

**Workflow:** create the app → promote through tracks (internal → closed → open → production).
- **Staged rollout:** production/open/closed support **percentage rollout** (manual bumps, e.g.
  5→20→50→100%); not available for the first-ever release.
- **Requirements (verify — dated):**
  - **Target API level: Android 15 / API 35+** for new apps and updates (must stay within ~1 year
    of the latest major). Expo: `android.targetSdkVersion`.
  - **Android App Bundle (.aab)** required (no APKs for new apps) — EAS produces `.aab` by default.
  - **Play App Signing** mandatory: you upload with an **upload key**, Google holds the **signing
    key**. ⚠️ Register **Google's** signing-key SHA-1/SHA-256 (Play Console → App Integrity) with
    Maps/Firebase/OAuth/Facebook — a frequent RN pitfall.
  - **Data safety form** — required; declare data collection/sharing incl. third-party SDKs.
  - **New personal accounts:** closed test with **≥12 testers for ≥14 continuous days** before
    production (was 20 pre-Dec 2024; **re-check**). Organization accounts are exempt. Google also
    checks tester engagement.
- **Signing / CI:** a **service account JSON** (Google Cloud → enable Play Android Developer API →
  create SA → grant release permission in Play Console). Tools like fastlane `supply` use
  `json_key_file`.

## Pre-registration & launch-day (verify current rules)
- **Google Play pre-registration** — list the app before launch; users pre-register and are notified/
  auto-installed at go-live. Set reward tiers by pre-registration count; needs a store listing + assets
  ready well ahead. Good for hype + day-one installs.
- **App Store** has no true "pre-register", but **pre-orders** play the same role (set an availability
  date; pre-orders convert on release day). Verify current pre-order rules.
- **Launch coordination** — align the store availability date, a staged rollout plan, and any
  region-gated availability (ties to `i18n` region-aware) so day-one isn't a 100% blind push.

## Beyond phones — TV, desktop, kiosk (different stores & constraints)
Same "verify current requirements" rule; the console and constraints differ:
- **TV** — **Apple tvOS** (App Store, focus-engine UX, separate build target) and **Android TV / Google
  TV** (Play, D-pad navigation, leanback, 10-foot UI). RN supports TV via `react-native-tvos`. Expo TV
  is community/experimental — verify current support. UX (remote focus, no touch) is the real work.
- **Desktop** — not a mobile store: **Electron** or **Tauri** (web stack → desktop), or **Mac Catalyst**
  for iOS→macOS. Distribution = Mac App Store / Microsoft Store / direct + auto-update (Squirrel,
  Tauri updater). Code-signing + notarization (macOS `notarytool`) is mandatory and easy to miss.
- **Kiosk** — a locked-down single-purpose device: Android **COSU/kiosk mode** (managed via an EMM/
  Android Management API, lock task mode) or iOS **Guided Access / Single App Mode** (via MDM). Release
  is through **MDM/enterprise deployment**, not the public store. Concerns: auto-restart, offline
  resilience (ties to local-first data), remote update, disabling system UI.
- For any of these, **fetch the current build target + store/deployment rules via `learn`** — they move
  faster than this baseline and are easy to get wrong.

## CI credentials checklist (store as encrypted secrets — never in the repo)
- **Apple:** ASC API key (Issuer ID, Key ID, base64 `.p8`); distribution cert `.p12` + password (or
  let ASC API/EAS manage signing); bundle ID + team ID.
- **Google:** service account JSON; upload keystore + passwords + alias; package name.
- **Expo/EAS** can hold the ASC API key + Play service-account JSON as EAS secrets and manage
  device credentials — reduces manual secret handling in CI. See `ci-cd` for wiring.

## Before you advise
State which store, detect the project's current target SDK/API level, and **re-verify any
date-stamped requirement** against the official page (`developer.apple.com`,
`support.google.com/googleplay/android-developer`). Flag store submission as irreversible-ish
(a rejected review costs days) — confirm readiness before submitting.
