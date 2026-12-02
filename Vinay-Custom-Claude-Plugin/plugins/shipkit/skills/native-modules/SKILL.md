---
name: native-modules
description: Write native code for React Native and Expo — TurboModules and Fabric components on the New Architecture, legacy bridge modules, Expo modules and config plugins, Kotlin/Java and Swift/Objective-C, JSI, main-thread rules, the JS/native boundary, autolinking, codegen, Gradle and CocoaPods, and debugging a native crash. Also when a native module is the wrong answer. Use for "write a native module", "wrap this SDK", "add a native view", "it crashes only on Android", "TurboModule", "JSI", "config plugin". Detects the RN version and architecture first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Native modules (bridging JS and platform code)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. **Run
`${CLAUDE_PLUGIN_ROOT}/VERSIONING.md` first** — detect the React Native version and **whether the New
Architecture is enabled**, because the correct module shape differs completely between them. Native
APIs and RN's module system both move fast: **fetch current signatures via `learn`; never write a
module API from memory.**

Pairs with `react-native` (the JS side and the toolchain), `expo` (config plugins, prebuild, EAS),
`debug` (a crash's root cause), and `mobile-release` (shipping the result).

## First — should this be native at all?
Native code is the most expensive code in a mobile project: two implementations, two toolchains, two
crash surfaces, and a rebuild for every change. Before writing any (`ENGINEERING.md`: should we?):

1. **Does a maintained library already do it?** Wrapping a well-kept community module beats owning one.
2. **Can the platform do it from JS?** Many capabilities now have JS APIs (Expo modules especially).
3. **Is it actually a performance problem?** "Native is faster" is not a reason — measure first
   (`performance`). Most perceived slowness is JS-side rendering, not the bridge.
4. **Who maintains it?** A native module outlives the person who wrote it and blocks RN upgrades.

**Good reasons:** an SDK that only ships native, a platform API with no JS surface, heavy computation
that genuinely must avoid the JS thread, or a performance-critical view. **Poor reasons:** it felt
faster, or a library exists but its API is disliked.

## Step 0 — Detect before writing a line
| What | Where | Why it decides the shape |
|---|---|---|
| **RN version** | `package.json` → `react-native` | Module APIs and codegen changed repeatedly |
| **New Arch on?** | `gradle.properties` `newArchEnabled`, `Podfile`/`RCT_NEW_ARCH_ENABLED`, `app.json` | **TurboModule/Fabric vs legacy bridge — completely different code** |
| **Expo or bare?** | `expo` dep, `app.json`, presence of `ios/`+`android/` | Expo modules + config plugin vs a bare native module |
| **Languages present** | existing `.kt`/`.java`, `.swift`/`.m` | Match the repo; don't introduce a second language |

**State what you detected in one line, then write for that.** A legacy bridge module in a New
Architecture app (or vice versa) fails in confusing ways.

## The architectures — what actually differs
- **Legacy bridge** — JS and native exchange **asynchronous, serialized (JSON) messages** over a queue.
  Everything is async; large or frequent payloads are the bottleneck.
- **New Architecture (TurboModules + Fabric)** — **JSI** lets JS hold a reference to a C++ object and
  call it **directly, synchronously**, with no serialization. Modules are **lazily loaded** and their
  interfaces are **generated from a typed spec (codegen)**, so a mismatch is a build error rather than
  a runtime `undefined`.
- **Codegen is the practical difference day to day**: you write a TypeScript spec (`NativeFoo.ts`) and
  the build generates the native interfaces you implement. **Change the spec → re-run the build**, not
  just Metro — a stale generated interface is a common confusing failure.
- **Fabric components** are the view equivalent of TurboModules, for custom native views.

**Expo modules** are a third option and usually the best one in an Expo app: a cleaner Kotlin/Swift API
over the same machinery, with less boilerplate. **Fetch the current Expo Modules API via `learn`** —
it evolves per SDK.

## The boundary — where the real bugs are
- **Crossing costs more than either side.** One call returning a batch beats a call per item in a loop.
  Chatty boundaries dominate profiles.
- **Types are narrow** — numbers, strings, booleans, arrays, maps. Everything else must be serialized;
  **JS has one number type**, so 64-bit integers lose precision (pass as string). Dates, binary data,
  and enums need an explicit convention on both sides.
- **Legacy bridge is always async** — a native method can't return a value synchronously. Promise or
  callback. JSI can be synchronous, but **a synchronous native call blocks the JS thread** — use it
  deliberately, not by default.
- **Errors must cross deliberately.** An uncaught native exception can crash the app rather than reject
  a promise. Catch on the native side, reject with a code and message the JS layer can act on.
- **Null/undefined semantics differ** between JS, Kotlin, and Swift — decide what an absent value means
  and enforce it at the boundary.

## Threading — the top cause of "works on my machine" crashes
- **UI work must happen on the main thread.** Touching a view off-main is undefined behaviour — it
  works in testing and crashes in the field. Android: `runOnUiThread`. iOS: `DispatchQueue.main`.
- **Native methods do not run on the JS thread**; long work must not block the caller's thread either.
  Do heavy work on a background queue and hand the result back.
- **Events emitted from native to JS** must be safe to emit before JS has subscribed (queue or drop
  deliberately) and must not be emitted after teardown — a late event to a released context crashes.
- **Race on module init** — JS calling a method before native setup completes is a classic startup
  crash. Make initialization explicit and awaited, not implicit.

## Platform specifics — the parts most often forgotten
**Android (Kotlin/Java):**
- **Permissions are requested at runtime**, and the result arrives asynchronously in an activity
  callback — plan for denial and "don't ask again". A module assuming permission is granted crashes.
- **Activity/context lifecycle** — holding an Activity reference leaks it and crashes on rotation or
  process death. Prefer application context where possible.
- **ProGuard/R8 strips or renames code** in release builds — reflection-based or JNI-referenced code
  needs keep rules, or **it works in debug and crashes only in release**.
- Gradle dependency conflicts between libraries are common; resolve deliberately rather than by
  forcing a version and hoping.

**iOS (Swift/Objective-C):**
- **Swift needs a bridging header/umbrella setup** to be visible to RN's Objective-C; missing setup
  shows as "module not found" rather than a useful error.
- **`Info.plist` usage descriptions are mandatory** for camera, location, photos, microphone, etc. —
  missing one is an **App Store rejection or an immediate crash on first use** (`mobile-release`).
- **CocoaPods must be re-installed after native dependency changes** (`npx pod-install`), and
  `Podfile.lock` is the source of truth for what's actually built.
- Static vs dynamic frameworks and `use_frameworks!` interact badly with some libraries — a known
  source of link errors.

## Autolinking, codegen, and the build
- **Autolinking wires the module in** — a correctly written module still needs the right package
  metadata to be discovered. A module that "isn't found" is usually this, not the code.
- **Native changes require a rebuild, not a Metro reload.** Reloading JS after editing Kotlin changes
  nothing — the most common wasted debugging hour (`react-native`).
- **Expo: a native change needs `prebuild`/a dev client**, not Expo Go — Expo Go ships a fixed native
  binary and cannot load custom native code. Configure it with a **config plugin** rather than editing
  `ios/`/`android/` by hand, or `prebuild` will overwrite the edit (`expo`).
- **Clean builds resolve a real class of stale-artifact failures** — but they're slow, so use them when
  evidence points there, not as a first reflex.

## Debugging a native crash
Per `debug`'s OODA loop, with native specifics:
1. **Get the real stack trace** — `adb logcat` (Android) or Xcode's console/device logs (iOS). **The
   JS red screen is not the crash**; the native log is.
2. **Note which platform and build type** — release-only points at ProGuard/R8, signing, or a missing
   plist entry; debug-only points at dev tooling.
3. **Symbolicate** release crashes, or the trace is meaningless addresses.
4. **Isolate the side** — does a minimal native call reproduce it without the JS layer? That splits
   "the module is wrong" from "how JS calls it is wrong".
5. **Check threading first** for anything intermittent or device-dependent — main-thread violations and
   init races produce exactly that signature.
Log the finding in `investigations/` (`STYLE.md`) — native fixes are hard-won and easily re-derived.

## API design for the JS side
- **Design the JS API first**, as if it were a normal TS module; the native implementation follows.
  A boundary shaped by native convenience is painful to use forever.
- **Promise-based, typed, with a documented error shape.** Ship types alongside — on the New
  Architecture the spec provides them.
- **Keep the surface small.** Every method is two implementations plus tests; a broad API is a
  permanent maintenance cost.
- **Feature-detect and degrade** — an API missing on one platform or OS version should be discoverable
  from JS, not a crash.

## Guardrails
- **Detect RN version and New Architecture state first** — the module shape depends on it entirely.
- **Never write a native module API from memory** → `learn` for current TurboModule/Expo Modules/
  platform signatures; cite source + date (`VERSIONING.md`).
- **Never do UI work off the main thread**; never hold an Activity reference past its lifecycle.
- **Builds and device logs are long-running** → visible terminal (`RUNTIME.md`); never capture
  `logcat`/Metro in-tool where the developer can't scroll back.
- **Test on both platforms and on a real device** before calling it done — simulators hide permission,
  performance, and hardware differences. Report what you actually ran (`ENGINEERING.md`).
- **Release builds differ from debug** — verify in release before shipping (ProGuard, signing, plist).
- **Never commit signing material or keystores** (`GIT.md`).
- **Comments follow the plugin standard** — and native code especially needs the **cross-boundary
  coupling** note (`ENGINEERING.md`): a native constant matching a JS enum must say so, in both files.
