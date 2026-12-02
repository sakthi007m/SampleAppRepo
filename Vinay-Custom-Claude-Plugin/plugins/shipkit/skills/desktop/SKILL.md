---
name: desktop
description: Build and ship desktop applications for Windows, macOS, and Linux — choosing between Electron, Tauri, .NET MAUI, WPF/WinUI, Flutter, and a PWA; process/security model, native OS integration (tray, notifications, file system, auto-start, deep links), local data and settings, auto-update, code signing and notarization, installers and packaging (MSI/MSIX, DMG, deb/rpm/AppImage/Flatpak/Snap), and store distribution. Use for "make this a desktop app", "package for Windows and Mac", "add auto-update", "sign the installer", "Electron or Tauri". Detects the existing desktop stack first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Desktop apps (Windows · macOS · Linux)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` ("should we build this?", tradeoffs) and
`${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English). This skill carries the **durable method** —
choosing a stack, the security model, packaging, signing, and updates. For **tool specifics** (a
current electron-builder option, Tauri's present API surface, today's notarization command), route to
`learn` — these change often and signing requirements especially. **Method here; current facts via
`learn`.** Pairs with `ui-ux` (the interface), `dotnet` (MAUI/WPF), `react-web` (an Electron/Tauri
renderer), `pwa` (the no-install alternative), and `infra` (CI builds, cross-OS).

## Step 0 — Detect what exists, and confirm the targets
| Signal | Stack |
|---|---|
| `electron` in `package.json`, `electron-builder`/`forge` config | **Electron** |
| `src-tauri/`, `tauri.conf.json` | **Tauri** |
| `<UseMaui>` in a `.csproj` | **.NET MAUI** → `dotnet` |
| `<OutputType>WinExe</OutputType>`, `.xaml` files | **WPF / WinUI / WinForms** → `dotnet` |
| `pubspec.yaml` with desktop platforms | **Flutter** |
| `manifest.json` + service worker, no shell | **PWA** → `pwa` |

**Then ask what you don't know:** which OSes must ship, whether it needs offline, what native access
it requires (file system, USB, background), and how it will be distributed (store, direct download,
enterprise MDM). These four answers pick the stack.

## Choosing the stack — honestly
**First ask whether it needs to be a desktop app at all.** A web app or a **PWA** installs, works
offline, and needs no signing, no installers, and no update infrastructure. Choose native packaging
when you need genuine OS integration, offline-first heavy data, background execution, or a store
presence — not because "desktop feels more serious" (`pwa`).

| Stack | Choose when | Real costs |
|---|---|---|
| **Electron** | You have a React/web app and want it on the desktop fast, with the widest ecosystem and the most predictable rendering | Large bundle (~100MB+, it ships Chromium), higher memory, you own Chromium security updates |
| **Tauri** | You want the same web UI far smaller and lighter, and you're comfortable with Rust for native bits | Uses the **OS webview**, so rendering differs per platform (WebKit on Linux/macOS, WebView2 on Windows) — test everywhere; smaller ecosystem |
| **.NET MAUI** | The team is C#, and you want desktop **and** mobile from one codebase | Windows + macOS only for desktop (no Linux); ecosystem thinner than web (`dotnet`) |
| **WPF / WinUI** | Windows-only line-of-business app, deep Windows integration | Not cross-platform at all — say so plainly if Linux/macOS is needed (`dotnet`) |
| **PWA** | Mostly online, no deep OS access, and you want zero install friction and instant updates | Limited OS integration, sandboxed file access, no store presence on some platforms (`pwa`) |

Other stacks exist (Flutter, Qt, Avalonia). They're outside this team's focus — if one is genuinely on
the table, fetch its current state via `learn` rather than defaulting to it.

**The honest default:** an existing web app → **Tauri if size/memory matter, Electron if ecosystem and
predictability matter**. An existing .NET team → **MAUI**, or WPF if Windows-only.

## Security model — the part that gets skipped
A desktop app runs with the user's full privileges. A web page in a shell is a much bigger deal than a
web page in a browser.

**Electron specifically** — its defaults have changed across versions; confirm current guidance via
`learn`, but the principles hold:
- **Keep `contextIsolation` on and `nodeIntegration` off** in the renderer. A renderer with Node
  access turns any XSS into arbitrary code execution on the user's machine.
- **Expose a narrow, explicit API from the preload script** (`contextBridge`) — specific functions,
  never the whole `ipcRenderer` or `require`.
- **Validate every IPC message in the main process.** Treat the renderer as untrusted input, exactly
  like an HTTP request (`backend`).
- **Never load remote content into a privileged window.** If you must show third-party content, use a
  sandboxed webview with no preload.
- **Block unexpected navigation and new-window opens**; open external links in the system browser.
- **Keep Electron updated** — you're shipping a browser engine, so its CVEs are yours.

**Tauri** — the allowlist/capability model is the security boundary: enable only the APIs the app
actually uses. Commands exposed to the frontend are your attack surface; validate their arguments.

**All stacks:**
- **Secrets don't belong in the app bundle.** Anything shipped can be extracted — no API secrets, no
  private keys. Use a backend for privileged operations (`backend`).
- **Store credentials in the OS keychain** (Windows Credential Manager, macOS Keychain, libsecret) —
  never in plain-text config or `localStorage`.
- **Validate file paths** from user input — path traversal is real when you have real file access.

## Native integration
Design these deliberately; each has a per-OS wrinkle and needs `learn` for current APIs.
- **Window state** — remember size/position, handle multi-monitor and DPI changes.
- **Tray/menu bar** — conventions differ: macOS menu bar vs Windows system tray. Include a way back to
  the window; a tray-only app users can't reopen is a support ticket.
- **Native menus and shortcuts** — `Cmd` on macOS vs `Ctrl` elsewhere; follow each platform's menu
  conventions rather than inventing one layout for all three.
- **Notifications** — permission and behavior differ per OS; they may be suppressed in focus modes.
- **File system** — use the native open/save dialogs. Respect OS conventions for where app data,
  config, and cache live (`AppData`, `~/Library`, XDG dirs) — don't write beside the executable, which
  fails on a locked-down install.
- **Deep links / custom protocol** — registered at install time; handle the app already running.
- **Auto-start on login** — ask permission in the UI first; a silently self-starting app is hostile.
- **Single-instance lock** when a second copy would corrupt state.
- **Graceful quit** — save state, and know that macOS keeps apps running after the last window closes.

## Local data
- **Settings** — small key-value store or a config file in the OS's config directory. Version it so an
  older file doesn't crash a newer app.
- **App data** — SQLite is the default for structured local data; it's embedded and reliable
  (`database` for schema/index method).
- **Migrations still apply.** A local DB has schema versions too, and you can't coordinate the rollout
  — users update at different times, so migrations must be forward-only and defensive.
- **Sync, if any, is a real feature** — conflict resolution, offline queue, and a "what wins" rule.
  Don't hand-wave it (`architecture`).
- **Assume the disk can be full, read-only, or on a network share.** Handle write failures visibly.

## Auto-update — plan it before the first release
Shipping v1 with no update path means every user is stranded on v1.
- **Pick the mechanism up front** — Squirrel/electron-updater, Tauri's updater, MSIX/Store updates,
  Sparkle on macOS. Each needs an **update feed** you host and **signed artifacts**.
- **Updates must be signed and verified** — an unsigned update channel is a remote code execution
  channel for anyone who can MITM or compromise the feed.
- **Design the UX**: silent background download + apply on restart is the least intrusive default.
  Never force a restart mid-work.
- **Support rollback** — keep the previous version installable and know how to pull a bad release.
- **Staged rollout** where the mechanism allows, so a bad build hits 5% not 100% (`mobile-release`).
- **Enterprise/MDM installs often disable auto-update** — those are updated centrally; don't fight it.

## Code signing and notarization — the step that blocks releases
Plan for this early; certificates take time to obtain and are the usual cause of a slipped launch.
- **Windows** — an Authenticode certificate. **OV certificates now generally require hardware/HSM
  storage**, which complicates CI. Unsigned apps get SmartScreen warnings that kill install rates.
- **macOS** — an Apple Developer ID certificate, **plus notarization** (upload to Apple, get a ticket,
  staple it). Without it, Gatekeeper blocks the app. Hardened runtime and entitlements are required.
- **Linux** — no equivalent gatekeeper, but sign repository packages (GPG) so package managers trust
  them.
- **Certificates live in CI secrets, never in the repo** (`GIT.md`, `infra`). Track expiry — an expired
  certificate stops releases cold.
- **Requirements change frequently** → confirm the current process via `learn` before promising a
  timeline.

## Packaging and distribution
| OS | Formats | Notes |
|---|---|---|
| **Windows** | MSI, MSIX, NSIS/exe installer, portable | MSIX for Store/modern deployment; per-user installs avoid admin prompts |
| **macOS** | DMG, PKG, `.app` | **Universal binary** (arm64 + x64) or ship both; arm64-only fails on Intel Macs |
| **Linux** | deb, rpm, AppImage, Flatpak, Snap | AppImage runs anywhere; Flatpak/Snap are sandboxed (check your file access still works) |

- **Build each OS on its own runner** — macOS builds and notarization require macOS. Matrix it in CI
  (`ci-cd`).
- **Architecture matters** — arm64 vs x64 on both macOS and Windows now. Publishing the wrong one is a
  top support issue (`infra`).
- **Stores** (Microsoft Store, Mac App Store) impose sandboxing and review; the Mac App Store in
  particular restricts APIs a directly-distributed app may use. Decide before building against an API
  the store forbids (`mobile-release` for store-process method).

## UI on the desktop
`ui-ux` applies fully — hierarchy, states, contrast, and simplification aren't web-only. Desktop adds:
- **Follow platform conventions** — menu placement, dialog button order (macOS and Windows differ),
  keyboard shortcuts, and the close/minimize behavior users expect.
- **Windows are resizable** — design for a range, including very large and very small, and remember
  multi-monitor DPI scaling.
- **Keyboard-first is expected.** Desktop users use shortcuts; full keyboard navigation is table
  stakes, not an accessibility extra (`a11y`).
- **Offline is the normal state**, not an edge case — every network call needs a visible failure state.
- **Respect the OS theme** (light/dark) and reduced-motion settings.
- **Native feel beats pixel-perfect brand consistency** across OSes; a Mac app that behaves like a
  Windows app feels broken.

## Testing and CI
- **Test on every OS you ship.** A CI matrix of Windows/macOS/Linux catches path, case-sensitivity,
  and rendering differences that never appear on the developer's machine (`infra` cross-OS).
- **E2E** — Playwright drives Electron; WebDriver/WinAppDriver for native Windows; Tauri's driver for
  Tauri. Cover launch, the main flow, and update-on-restart.
- **Test the installer, not just the app** — install, launch, update, and uninstall on a clean machine.
  A broken uninstaller is a real and common defect.
- **Verify signing in CI** and fail the build if an artifact is unsigned.
- Run what you can and report real output (`ENGINEERING.md` auto-verify).

## Guardrails
- **Ask what actually needs to be native** before packaging — a PWA may be the correct answer and
  saves the entire signing/update/installer burden (`pwa`).
- **Detect the existing stack**; don't propose a rewrite because you'd have picked differently.
- **Never assert a signing requirement, store policy, or tool option from memory** → `learn`, cite
  source + date, mark unverified `Needs-validation`. These change frequently.
- **Security defaults are not optional** — context isolation on, node integration off, IPC validated,
  no secrets in the bundle, credentials in the OS keychain.
- **Never commit certificates, provisioning profiles, or signing passwords** (`GIT.md`).
- **Plan auto-update and signing before v1**, and say so if the user hasn't — retrofitting is painful.
- **Confirm before running a build, publish, or release command** — these produce distributable
  artifacts and can cost money or reach users.
