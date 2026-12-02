# Prompt: run the app & drive an end-to-end check (mobile + web)

> **Stack:** React Native / Expo (mobile), and/or Playwright (web E2E). Included by the
> scaffolder only when those are detected. All commands use tools **on PATH** — never hardcode an
> SDK, Android Studio, or Xcode path; each developer's environment differs.

## Task
Verify **`<change>`** actually works by launching {{PROJECT_NAME}} and exercising the real
{{screen/route}} — not just typecheck/tests.

## Pick the target

### Android (emulator or device)
```bash
adb devices                         # is anything connected?
emulator -list-avds                 # available virtual devices
emulator -avd "<avd-name>" &        # boot one (backgrounded)
adb wait-for-device
# physical device only: let it reach Metro
adb reverse tcp:8081 tcp:8081
{{RUN_ANDROID e.g. npx expo run:android  /  npx react-native run-android}}
adb logcat --pid=$(adb shell pidof -s {{APP_ID}})   # watch app logs
```

### iOS (macOS only — simulator)
```bash
xcrun simctl list devices available            # pick a booted-able device
xcrun simctl boot "<device-name>"              # e.g. "iPhone 15"
open -a Simulator
npx pod-install                                # bare RN only
{{RUN_IOS e.g. npx expo run:ios  /  npx react-native run-ios}}
```

### Expo (fastest inner loop, no native build)
```bash
npx expo start                      # then press a (Android) / i (iOS), or scan for a device
```

## Drive the flow
1. Navigate to the {{screen}} the change touches.
2. Perform the user action the change is about; confirm the expected result on-screen.
3. Watch logs (`adb logcat` / Metro console / simulator logs) for warnings or red-box errors.
4. **Native changes** (anything under `android/` or `ios/`, or a new native module) need a full
   `run-android`/`run-ios` rebuild — a Metro/JS reload will NOT pick them up. Say so if you skip it.

## Automated E2E (if configured)
```bash
# Web (Playwright)
npx playwright test {{--project=chromium}}
npx playwright test --ui            # interactive, for debugging a failing spec

# Native (if the repo uses one)
{{Detox:}}  detox build -c <config> && detox test -c <config>
{{Maestro:}} maestro test <flow.yaml>
```

## Report
State exactly what you ran, on which target (emulator/simulator/device + OS version), what
passed, what failed (with the error), and anything you could NOT verify (e.g. needs a physical
device, a signed build, or a platform you don't have). Never report "verified" for something you
only typechecked.
