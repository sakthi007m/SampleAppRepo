---
name: testing
description: Testing reference for frontend/mobile — test pyramid, what to test at which level, Vitest/Jest + React Testing Library (web), Playwright (web E2E), Detox/Maestro (RN E2E), mocking, meaningful coverage. Use when writing/reviewing tests, choosing a test level, or debugging flaky tests. Detects the installed runner first.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# Testing — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (shift-left, TDD/BDD when logic warrants) and
`${CLAUDE_PLUGIN_ROOT}/STYLE.md`. **Detect the installed stack first** (per `VERSIONING.md`): grep
`package.json`/config for `vitest`/`jest`, `@testing-library/*`, `@playwright/test`, `detox`,
`maestro`, `cypress`. Advise for what's there; don't impose a new runner unprompted.

## Pick the level (test pyramid — most value per second)
- **Unit** — pure logic, reducers, utils, hooks (`@testing-library/react-hooks` / `renderHook`). Fast,
  many. Test behavior + edge cases (empty/null/error paths), not implementation detail.
- **Component/integration** — a component with its real children + state, user-visible behavior via
  **React Testing Library** (query by role/label/text, NOT by test-id or class). This is the sweet
  spot for UI — most bang for the buck.
- **E2E** — critical user journeys only (login, checkout, the money path). Slow, few, high-value.
  Web = **Playwright**; RN = **Detox** or **Maestro**. Don't E2E what a component test already covers.
Rule of thumb: push a test as low as it can go while still proving the thing you care about.

## Web — Vitest/Jest + React Testing Library
- **Query by accessibility** (`getByRole`, `getByLabelText`) — ties tests to what users perceive and
  doubles as an a11y check (see the `a11y` skill). `getByTestId` is the last resort.
- **User events** via `@testing-library/user-event` (not raw `fireEvent`) — it models real interaction.
- **Async** — `findBy*` / `waitFor`; never an arbitrary `setTimeout`. Assert on the resolved UI.
- **Vitest** for Vite projects (native ESM, fast, Jest-compatible API); **Jest** where already set up.
  Don't mix both.

## Web E2E — Playwright
- Prefer role/text locators + web-first assertions (`await expect(locator).toBeVisible()`) which
  auto-wait — the antidote to flake. Avoid hard sleeps.
- Isolate state (fresh context per test); mock the network at the boundary (`page.route`) for
  determinism, or seed a known backend state.

## React Native E2E
- **Detox** (gray-box, syncs with the RN bridge/runloop — less flake) or **Maestro** (simpler YAML
  flows, black-box). Run on the emulator/simulator toolchain from the `react-native`/`get-it-running`
  skills. iOS E2E is macOS-only.

## Mocking — mock the boundary, not the world
- Mock network (MSW for web is the gold standard — intercepts at the network layer, one mock for
  tests + dev), timers, and truly external services. **Don't** mock the thing under test or so much
  that the test proves nothing. Prefer real modules; fake only I/O.

## Coverage that means something
- Coverage is a **floor-finder** (untested branches), not a goal. 100% of trivial getters proves
  nothing; a covered-but-unasserted line is a lie. Target the risky logic and the edge cases.
- Flaky test = a real signal (a race, a shared-state leak, a time/locale assumption). Fix the cause;
  don't `retry` it into green.

## Before you advise
Detect the runner + E2E tool actually installed and match your guidance to them (per `VERSIONING.md`).
For a version-specific API, confirm against that tool's current docs rather than asserting from memory.
