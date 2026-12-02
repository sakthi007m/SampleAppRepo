# Setup & Usage — {{PROJECT_NAME}} AI Workspace

<!-- SKELETON: the scaffolder fills {{...}} from the detected stack + the developer's machine.
     NEVER write an absolute SDK/tool path here — reference tools on PATH and let each dev's
     environment resolve them. Delete the mobile section if the app isn't RN/Expo. -->

This workspace lets you (and Claude) ask questions about and safely change **{{PROJECT_NAME}}**
with the right conventions and guardrails already loaded via `CLAUDE.md`.

## Dependencies

| Dependency | For | Check |
|---|---|---|
| Claude Code | the whole point | `claude --version` |
| Node.js {{MIN_NODE}} | build/dev | `node --version` |
| {{PACKAGE_MANAGER: npm/pnpm/yarn}} | installing deps | `{{pm}} --version` |
| Git | branches, PRs | `git --version` |

<!-- OMIT IF NOT MOBILE: -->
### Mobile toolchain (React Native / Expo)
| Dependency | For | Check |
|---|---|---|
| Watchman (optional) | file watching | `watchman --version` |
| Android Studio + SDK | Android builds/emulator | `adb --version` |
| Android emulator | run on Android | `emulator -list-avds` |
| JDK {{JDK_VERSION}} | Android build | `java -version` |
| Xcode + CLI tools (macOS only) | iOS builds/simulator | `xcrun --version` |
| CocoaPods (bare RN, macOS) | iOS native deps | `pod --version` |
| EAS CLI (if `eas.json`) | cloud builds | `eas --version` |

> Set `ANDROID_HOME` / `JAVA_HOME` per your own machine — do NOT copy someone else's paths.
> Ensure `adb`, `emulator`, and (macOS) `xcrun` are on your `PATH`.

## One-time setup

```bash
# 1. Claude Code — install if missing (see the Claude Code docs for your OS)
claude --version

# 2. Install deps (from the app directory {{APP_DIR}})
{{pm}} install

# 3. Env file — copy the example and fill real values (ask a teammate for secrets; never commit)
cp .env.example .env.local     # if the app uses env files

# 4. Smoke test
{{DEV_COMMAND e.g. npm run dev  /  npx expo start}}
```

<!-- OMIT IF NOT MOBILE: -->
```bash
# Android: start an emulator, then run
emulator -avd "$(emulator -list-avds | head -1)"
{{RUN_ANDROID e.g. npx expo run:android  /  npx react-native run-android}}

# iOS (macOS): boot a simulator, then run
xcrun simctl boot "{{SIMULATOR_NAME}}"
{{RUN_IOS e.g. npx expo run:ios  /  npx react-native run-ios}}
```

## Open the workspace in Claude
Open {{WORKSPACE_DIR}} as the working directory so `CLAUDE.md` loads. {{IF SEPARATE FROM CODE:
add the code repo as an additional working directory.}}

## Day-to-day usage
Ask in plain English. `CLAUDE.md` gives Claude the routing rules, conventions, and glossary.

- **Investigation (read-only):** "How does {{EXAMPLE_FEATURE}} work?" / "Where is {{X}} defined?"
- **Changes (say so explicitly):** "Add {{feature}} following the {{convention}}." Claude follows
  the matching file in `prompts/`.

## Verify a change actually works
- Web: `{{BUILD_COMMAND}}` then exercise the real route ({{Playwright: `npx playwright test` if present}}).
- Mobile: run on an emulator/simulator and drive the real screen; native changes need a rebuild,
  not just a Metro reload.

## Gotchas
{{2–5 real gotchas for this stack, discovered during scaffolding. Examples:
- Query keys must match between server and client (Next.js SSR).
- Native module changes require `run-android`/`run-ios`, not a JS reload.
- `.env.local` is real and secret — never share/commit it.}}
