---
name: expo
description: Expo reference — dev workflow (dev client vs Expo Go, prebuild/CNG, expo-doctor), config plugins and small native tweaks, environment and app variants, EAS Build/Submit/Update (OTA), runtime versions, SDK upgrades, debugging and profiling, and the OTA-vs-rebuild decision. Use when building, running, updating, upgrading, debugging, or submitting an Expo app. For store console use mobile-release; for release rollout use release-strategy; for the native layer use react-native.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Expo + EAS — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`.
**First, run `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`** — detect the **Expo SDK** from
`package.json` (`expo`), plus `app.json`/`app.config.*` and `eas.json`. Each SDK pins a specific
RN + React and has its own docs (SDK selector at `docs.expo.dev`). Baseline **current as of
2026-07**; detected SDK wins — a fact true on SDK 57 may be false on SDK 50.

Per `${CLAUDE_PLUGIN_ROOT}/RUNTIME.md`: **`expo start`, Metro, and native builds are long-running and
interactive** (QR code, device picker, `r`/`j` keys) — they belong in a **visible VS Code terminal**,
never an in-tool call. The developer needs the QR and the live error stream. Publishing an OTA update
or submitting a build **reaches real users** — that is a non-local action: state the channel/profile
and get an explicit yes first.

**Writing an Expo module or a config plugin** (Kotlin/Swift, wrapping a native SDK, a native crash)
→ `native-modules`. Remember Expo Go ships a fixed native binary and **cannot load custom native
code** — that needs a dev client.

## Baseline (as of 2026-07)
- **Expo SDK 57** → RN 0.86, React 19.2 (SDK 56 = RN 0.85). **New Architecture is default since
  SDK 53, mandatory since SDK 55** — optional on older SDKs, so detect first.
- Classic `expo build:*` (Turtle) and `expo publish` (Classic Updates) are **removed/EOL** — use
  EAS. In a project's scripts, they're a migration flag.

## Dev workflow
- `npx expo start` (dev server), `--dev-client` (use a development build, not Expo Go),
  `--tunnel` (remote device). `npx expo install <pkg>` for version-matched deps.
- **Dev Client vs Expo Go:** Expo Go only runs pure-managed apps with no custom native; a **Dev
  Client** (your own build) is standard once you have custom native modules/config plugins.
- **Continuous Native Generation (CNG):** the modern model — no committed `ios/`/`android/`, config
  via `app.json` + config plugins, run `npx expo prebuild` to (re)generate native dirs on demand.
  The old "managed vs bare" split is gone. `npx expo-doctor` diagnoses dependency/config issues.

## EAS Build
- `eas build:configure` scaffolds `eas.json`. `eas build -p android|ios|all` (cloud default);
  `--local` runs the same pipeline on your machine; `--auto-submit` chains submission.
- Profiles in `eas.json`: `development` (dev client + internal distribution), `preview`
  (production-like internal test build), `production` (store release). Use `extends` to inherit.
- EAS manages signing credentials (iOS certs/profiles/push keys, Android keystore/FCM) —
  `eas credentials` to inspect. Collaborators build without Apple-team access.

## EAS Update (OTA) — and the rebuild decision
- `eas update --channel <name> --message "..."`. **Branch** = a line of updates; **channel** = what
  a build points at (`build.<profile>.channel` in `eas.json`). Recommended: keep channel and branch
  the same name so you never touch branches directly.
- **Safe as an OTA update:** JS logic, styling, images, layout/copy, translations (staged % rollout
  supported). **Requires a full rebuild instead:** any native code/dependency change, new
  permissions, an **SDK bump** — anything needing a new binary.
- Compatibility is gated by **`runtimeVersion`** — an update only reaches builds with a matching
  runtime version. This is the safety mechanism; get it wrong and you ship a JS bundle to an
  incompatible binary.

## Versioning
- `cli.appVersionSource: "remote"` (EAS owns build numbers) + per-profile `autoIncrement: true`
  (bumps Android `versionCode` / iOS `buildNumber`).
- **`runtimeVersion` policy** (root or per-platform): `appVersion` / `nativeVersion` / `sdkVersion`
  / **`fingerprint`** (recommended — hashes all native-affecting inputs so an incompatible OTA is
  near-impossible; cost: rebuild more often).

## EAS Submit
`eas submit -p ios|android` (`--latest` submits the most recent build). Store-side requirements
(service-account JSON, ASC API key, testing tracks, data-safety/privacy) → see `mobile-release`.
Rollout percentages, halt criteria, and the rollback plan → `release-strategy`.

## Config plugins — the small-tweak mechanism
With CNG there is no committed `ios/`/`android/` to hand-edit, so **native tweaks go through config
plugins**. This is the part teams get stuck on.

- **Most tweaks need no plugin at all.** Permissions strings, icons, splash, scheme, bundle id,
  orientation, and many library settings are plain `app.json` / `app.config.js` fields, or props on
  the library's own plugin (`["expo-camera", { "cameraPermission": "..." }]`). **Check the library's
  documented plugin props before writing anything** — most needs are already covered.
- **Write a local config plugin** only for what config can't express — an extra entitlement, a Gradle
  or Podfile tweak, an `Info.plist` key, an Android manifest attribute. A plugin is a function that
  receives the generated config and returns a modified one, applied during prebuild.
- **`app.config.js` over `app.json`** once you need logic — environment-dependent names, ids, icons,
  or plugin lists. It can read `process.env` and export different config per variant.
- **Never edit `ios/` or `android/` directly in a CNG project.** The change works locally and then
  vanishes on the next `prebuild --clean` or cloud build, producing "it worked on my machine and broke
  in CI" — a very common and confusing failure.
- **`npx expo prebuild --clean`** regenerates natives from scratch; run it after changing plugins or
  native deps to confirm the config actually produces what you expect. Inspect the generated files to
  verify — don't assume.
- **A wrongly-ordered or failing plugin breaks the build with an opaque error.** When a build fails
  right after a plugin change, revert it and reapply in isolation.

## Environments and app variants
- **`EXPO_PUBLIC_*` env vars are inlined into the JS bundle at build time — they are public.** Never
  put a secret there; anything shipped to a device can be extracted (`GIT.md`, `integrations`).
- **Real secrets belong on the server** or in EAS build-time secrets (available to the build, not the
  app bundle). If the app needs privileged data, it calls a backend that holds the key (`backend`).
- **Install dev/preview/production side by side** by varying the bundle id / package name and app name
  per variant in `app.config.js`. Testers can then keep the production app installed while testing —
  worth setting up early.
- **`extra` in app config** carries build-time values readable at runtime via expo-constants; still
  public, same rule.

## Debugging and profiling
- **Read the actual error first.** A red screen names the file and line; the Metro terminal often
  carries the real cause above the stack.
- **Clear the caches when behavior is impossible** — `npx expo start --clear` (Metro cache). Stale
  bundler cache explains a large share of "my change isn't showing up".
- **Native logs when JS logs aren't enough** — `npx react-native log-android` / logcat, or Xcode's
  console. A crash on launch with no JS error is native; JS logging won't reach it (`react-native`).
- **Reinstall the dev client after adding a native dependency.** Adding a native module and reloading
  JS gives a confusing "module not found / null" — the binary doesn't contain it yet. This is the
  single most common Expo confusion.
- **`npx expo-doctor`** for dependency/config mismatches, and `npx expo install --check` to align
  package versions with the SDK. **Mismatched versions cause bugs that look like your code.**
- **Performance** — startup, list performance, and re-renders → `performance`; RN DevTools and the
  profiler → `react-native`.

## Upgrading the SDK
Yearly-ish and the main maintenance cost. Treat it as its own task, not a side change.
1. **Read the release notes and the upgrade guide for the exact target SDK** — fetch them
   (`VERSIONING.md`); don't upgrade from memory.
2. **Upgrade one SDK at a time.** Jumping several majors compounds unrelated breakages into one
   unreadable failure.
3. `npx expo install expo@<version>` then `npx expo install --fix` to realign dependencies.
4. **Check every third-party native dependency** for a version supporting the new SDK/RN — an
   unmaintained native module is the usual blocker, and finding that early changes the plan.
5. `npx expo prebuild --clean`, rebuild, and **run on both platforms** — SDK upgrades break iOS and
   Android differently.
6. **An SDK bump always requires a new build; it can never be an OTA.** Plan the store release
   (`release-strategy`, `mobile-release`).
7. Run the full gate afterwards (`checklists` pre-release) — upgrades are exactly when regressions hide.

## Common traps
- **Editing `ios/`/`android/` in a CNG project** → the change disappears on the next prebuild.
- **Adding a native module and only reloading JS** → rebuild the dev client, not just Metro.
- **Publishing an OTA to a mismatched `runtimeVersion`** → the update never applies, or worse, applies
  to an incompatible binary. Verify before publishing.
- **Assuming Expo Go is enough** → it can't run custom native modules; you need a dev build.
- **Mismatched dependency versions** (installing with plain npm instead of `npx expo install`) →
  subtle runtime bugs. Use `expo install`.
- **Putting a secret in `EXPO_PUBLIC_*`** → shipped to every device, publicly readable.
- **Testing only on a simulator** → performance, permissions, push, and camera behave differently on
  real devices. Test on real hardware before release.

## Verify
Run on a dev client / emulator **and a real device** and drive the real screen. For an OTA, confirm
`runtimeVersion` matches the target build **and test the update against a build of the currently
released binary** — not against your development build. For a native/SDK change, confirm a rebuild —
not an update — is used. Report the actual result (`ENGINEERING.md` auto-verify).
