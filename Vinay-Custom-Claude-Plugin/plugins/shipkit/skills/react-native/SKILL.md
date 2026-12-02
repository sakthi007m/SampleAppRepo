---
name: react-native
description: React Native core reference (non-Expo, or Expo's native layer) — New Architecture, Metro, run commands, when a native rebuild is needed vs a JS reload, Android/iOS toolchain & release signing, RN DevTools. Use when building/running/debugging RN or a release build. For Expo/EAS use expo; for store submission use mobile-release.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# React Native (core) — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`.
**First, run `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`** — detect `react-native` from
`package.json`/`Podfile.lock`, and platform targets from `android/build.gradle` + `ios/Podfile`.
The New-Architecture default and min-platform versions **changed at RN 0.76** — detect before
advising. Baseline **current as of 2026-07**; detected version wins. RN docs are versioned at
`reactnative.dev/docs/<version>`.

**Writing native code** — a TurboModule/Fabric component, an Expo module, a config plugin, wrapping a
native-only SDK, or debugging a native crash → `native-modules` (it detects the architecture first,
since the module shape differs completely between the bridge and the New Architecture).

## Baseline (as of 2026-07)
- RN **0.86** (0.85 also supported). **New Architecture (Fabric + TurboModules + Bridgeless) is
  default since RN 0.76**; the **legacy architecture was frozen June 2026** (no new features) —
  treat the old bridge as end-of-life, write New-Arch-only. On ≤0.75 New Arch is opt-in — if the
  project is older, say so and adjust.
- Min platforms (RN 0.76+): **iOS 15.1+**, **Android SDK 24+**, **JDK 17**, **Node 22.11+**.

## Run & the fast loop
- Run: `npx react-native run-android` / `run-ios` (or `npm run android`/`ios`). Release variant:
  `npm run android -- --mode release`.
- **JS/TS change → Fast Refresh** (Metro hot-reloads, no rebuild). Android needs
  `adb reverse tcp:8081 tcp:8081`; iOS over Wi-Fi.
- **Native rebuild REQUIRED when:** editing native code, adding/removing a dependency with native
  modules, changing native config (`Info.plist`, `AndroidManifest.xml`, Gradle), or first install
  on a device. A Metro reload won't pick these up — call this out in reviews.
- `@react-native-community/cli` is **no longer bundled** (since 0.76) — must be an explicit
  `package.json` dep if the project relies on it.

## Toolchain
- **Android:** Android Studio, SDK Platform 35 (Android 15), Build-Tools 36, JDK 17. `adb devices`,
  launch an AVD (`emulator -avd <name>`), `adb logcat` for native logs. Set `ANDROID_HOME`, put
  `platform-tools` + `emulator` on PATH — **never hardcode an SDK path** (per the plugin's rules).
- **iOS (macOS only):** Xcode + CLT, CocoaPods (`bundle exec pod install`). Simulators via
  `xcrun simctl list` / `xcrun simctl boot`.

## Release signing
- **Android:** generate an upload keystore (`keytool -genkeypair -v -storetype PKCS12 -keystore
  my-upload-key.keystore -alias my-key-alias -keyalg RSA -keysize 2048 -validity 10000`), keep
  credentials in `~/.gradle/gradle.properties` (never commit them — per `GIT.md`), wire
  `signingConfigs.release`, build an **.aab** (`npx react-native build-android --mode=release`).
  Use Play App Signing. Store submission → see `mobile-release`.
- **iOS:** manage signing in Xcode (team + provisioning profile) or Fastlane/ASC API key in CI.

## Debugging (current)
- **React Native DevTools** is the built-in debugger (breakpoints, Components inspector, profiler) —
  open via Dev Menu or press `j` in the CLI. **Flipper and the old Chrome remote JS debugger were
  removed in 0.76.** Metro **no longer forwards `console.log`** — use the DevTools Console panel or
  native logs (`adb logcat` / Xcode Console).

## Verify
Build for the platform, run on a real emulator/simulator, drive the actual screen. For a native
change, confirm a full rebuild (not a reload). Report the real outcome (per `ENGINEERING.md`).
