---
name: get-it-running
description: Get a project running from zero when a dev/tester has no or partial environment — detects missing tools, installs/configures them (safe steps auto, risky ones pause), verifies the app launches. Use for "does this work?", "get this running", "set up my environment".
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Write, Edit, Glob, Grep, Bash, AskUserQuestion
---

# Get it running (env bootstrap + smoke test)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, bullet-first, ask when blocked) and
`${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` — run the **OODA loop** per gap/failure: Observe (actual
error/probe output) → Orient (why) → Decide (safest fix) → Act → Verify (re-probe). Don't
guess-and-retry. Take ownership — don't just hand over a wall of instructions.

**`${CLAUDE_PLUGIN_ROOT}/RUNTIME.md` governs every command here** — this skill runs more of them than
any other. Specifically: one plain line before anything that installs or changes state; **localhost
only** (a `.env` key is not permission to hit the service behind it); and the **dev server goes in a
visible VS Code terminal**, never captured in-tool — the developer must be able to watch it boot and
re-read the errors. Confirm the project's ports once and print the URL when it's up.

## Autonomy boundary (important)
- **Auto-run** safe, idempotent, project-local steps: `npm/pnpm/yarn install`, `npx pod-install`,
  copy `.env.example`→`.env.local`, boot an existing emulator/simulator, start the dev server.
- **Pause and confirm** before anything OS-level / heavy / admin / hard to undo: installing Node,
  Xcode, Android Studio, SDKs, JDK, Homebrew/winget/choco packages, global npm installs, creating a
  new emulator/AVD, changing PATH or env vars. Show the exact command and ask first.
- Never install with sudo/admin silently. Never touch secrets or push anything.

## Step 0 — Detect OS + system package manager (once)
Detect the real OS **robustly** — the naive `uname` check misclassifies Windows. On Windows via Git
Bash, `uname -s` returns `MINGW64_NT…`/`MSYS…` (not "Windows"); macOS is `Darwin`; Linux is `Linux`.
Pair `uname` with the env fallback to catch Windows-in-Git-Bash:
```bash
case "$(uname -s 2>/dev/null)" in
  Darwin*)                 OS=mac ;;
  Linux*)                  OS=linux ;;
  MINGW*|MSYS*|CYGWIN*)     OS=windows ;;
  *) [ "$OS" = "Windows_NT" ] && OS=windows || OS=unknown ;;   # $OS/$OSTYPE fallback
esac
echo "OS=$OS"
```
Then detect the **system package manager** for tool installs (decides how you close gaps in Step 3,
saves the user manual PATH setup):
- **mac** → `brew` (`command -v brew`). If absent, Homebrew itself is the first pause-and-confirm install.
- **windows** → `winget` (built into modern Win) or `choco` (`command -v winget || command -v choco`).
- **linux** → the distro's manager: `apt`/`dnf`/`pacman`/`zypper` (`command -v apt-get dnf pacman zypper`).
Also detect which of npm/pnpm/yarn the repo uses (lockfile). Note: **iOS builds are macOS-only** —
on Windows/Linux iOS is not possible; steer to Android or a Mac.

## Step 1 — Read the project, build the requirement list
From `package.json` (+ `app.json`/`eas.json`/`android/`/`ios/` if present) determine what the app
NEEDS to run: Node version, package manager, and — if RN/Expo — the mobile toolchain. Produce a
short checklist. Don't ask what you can detect.

## Step 2 — Probe what's present (one batch)
Run the checks quietly, collect results, report as a compact table. Only the relevant ones:

```bash
node --version; npm --version            # or pnpm/yarn
git --version
# mobile only:
adb --version 2>/dev/null                # Android SDK platform-tools
emulator -list-avds 2>/dev/null          # Android emulators
java -version 2>&1 | head -1             # JDK (Android)
xcrun --version 2>/dev/null              # macOS/iOS
pod --version 2>/dev/null                # CocoaPods (bare RN, macOS)
eas --version 2>/dev/null                # if eas.json
npx playwright --version 2>/dev/null     # if Playwright in deps
```
Report each as: `✓ present (version)` / `✗ missing` / `⚠ wrong version`.

## Step 3 — Close the gaps (own it, respect the boundary)
For each gap, in dependency order (Node → pkg mgr → deps → platform tools → devices):
- **Safe step** → run it, show the result in one line.
- **Risky step** → one-line what's needed + the exact command **for the detected OS** (Step 0), then
  **ask to proceed** (AskUserQuestion, 2–4 options). After each fix, re-probe just that item.

### Prefer the managed install — it sets up PATH for you (key simplification)
Install a missing tool through the **system package manager** detected in Step 0, not by hand. A
managed install registers the binary on `PATH` automatically; a manual install (download + unzip a
tarball/zip) forces the user to edit their shell profile or Windows System Environment Variables —
the exact "command not found after installing" friction we're removing. Default to:

| Tool | mac (`brew`) | windows (`winget` / `choco`) | linux (apt example) |
|---|---|---|---|
| Node (use an nvm if the repo pins a version) | `brew install node` | `winget install OpenJS.NodeJS` / `choco install nodejs-lts` | `sudo apt install nodejs npm` (or `nvm`) |
| Git | `brew install git` | `winget install Git.Git` / `choco install git` | `sudo apt install git` |
| JDK (Android) | `brew install --cask temurin` | `winget install EclipseAdoptium.Temurin.17.JDK` / `choco install temurin` | `sudo apt install openjdk-17-jdk` |
| Watchman (RN, optional) | `brew install watchman` | — | — |

Rules for this:
- **Only pick the manager that's actually present** (Step 0). If none is (e.g. no Homebrew on mac, no
  winget/choco on Windows), the *first* pause-and-confirm step is installing that manager — offer it,
  don't assume it. Never guess between winget and choco; use whichever `command -v` found.
- **If the repo pins a Node version** (`.nvmrc`/`engines`/Volta), prefer a version manager (`nvm`,
  `fnm`, `volta`) over a bare `brew/winget install node`, so the pin is honored. Say why.
- **Still show the command and ask first** — a managed install is OS-level (per the autonomy
  boundary); convenience doesn't remove the confirm.
- **If a manual PATH edit is genuinely unavoidable** (no manager, or a tool shipping as a zip like
  the Android SDK cmdline-tools), give the *exact* line to add and where — the shell profile on
  mac/linux (`~/.zshrc`/`~/.bashrc`), `setx PATH` or the System Environment Variables dialog on
  Windows — and confirm before changing it.

## Step 4 — Verify it actually launches
- Install deps if not done. Copy env file if the repo uses one (flag any value the user must fill).
- Start the app: web `{{dev command}}`; Expo `npx expo start`; RN `run-android`/`run-ios` on a
  booted device. Confirm it reaches "ready"/serves/renders — report the real outcome, not a guess.
- If it fails: **symptom → root cause → fix**. If the cause needs the user (missing secret, no
  simulator, admin), ask one crisp question.

## Step 5 — Hand back + offer workspace docs (context-first)
3 bullets max: what's now working, what you installed/changed, what's left (one action each). Don't
commit or push.

Then, having built real context on the project's structure + package manager, **offer docs —
suggest, don't impose:**
- **No `CLAUDE.md` / workspace docs yet** → offer to scaffold:
  "Want me to generate a `CLAUDE.md` + `SETUP.md` for this repo? I'll run `/shipkit:scaffold-workspace`."
- **Docs exist and look good** → say so, offer a targeted refresh only:
  "`CLAUDE.md` already covers the stack well. I can add a section on X or update the stale Y — say the word."
- **Docs exist but partial/stale** → name the specific gap and offer the smallest edit.
Never overwrite existing good docs. Offer the improvement, let the user choose. Then offer to run
the app or start a task next.

## Edge cases to name (briefly, only if hit)
- iOS requested on Windows/Linux → not possible; use Android or a Mac. Say it in one line.
- Corporate proxy / cert breaking npm → point at the fix, don't thrash.
- No emulator/simulator exists yet → creating one is a *pause-and-confirm* step.
- Monorepo → identify which app the user means before installing everything.
