---
name: a11y
description: Accessibility (a11y) reference + lightweight review for web/mobile UI — semantic HTML/roles, keyboard, focus, ARIA, contrast, screen readers (web) and a11y props (RN/Expo). Use when building/reviewing UI or for "is this accessible", "a11y", "WCAG". Detects the stack first.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# Accessibility (a11y) — reference + review

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, one-line
findings `file:line → issue → fix`, advisory). Detect **web vs React Native** first — the APIs differ
(HTML/ARIA vs RN accessibility props) — then apply the matching guidance. Target **WCAG 2.2 AA**
unless the project states otherwise.

Accessibility is not a feature; it's correctness for a slice of users. Most wins are cheap and
structural — semantic elements, labels, focus — not bolt-on ARIA.

## Web (React / Next.js)
Priority order (highest-impact first):
1. **Semantic HTML over ARIA.** Use `<button>`, `<a href>`, `<nav>`, `<main>`, `<label>`, headings
   in order. A `<div onClick>` is the most common a11y bug — not focusable, not keyboard-operable, no
   role. First rule of ARIA: don't use ARIA if a native element does the job.
2. **Keyboard.** Everything interactive reachable by Tab and operable by Enter/Space; visible focus
   ring (don't `outline: none` without a replacement); logical focus order; no keyboard traps.
3. **Labels & names.** Every input has a `<label>` (or `aria-label`); icon-only buttons have an
   accessible name; images have meaningful `alt` (or `alt=""` if decorative).
4. **Focus management.** On route change / modal open, move focus deliberately; return focus on
   close; trap focus inside an open dialog; use `<dialog>` or a headless lib that handles this.
5. **Contrast & motion.** Text contrast ≥ 4.5:1 (3:1 for large text); don't encode meaning in color
   alone; honor `prefers-reduced-motion`.
6. **Live regions & state.** `aria-live` for async updates (toasts, validation); reflect state with
   `aria-expanded`/`aria-selected`/`aria-invalid`, not just styling.
Tooling: `eslint-plugin-jsx-a11y` (static, in-editor), `@axe-core/react` or the axe DevTools
extension (runtime), Playwright + `@axe-core/playwright` for CI. The `tester` agent can run an axe
pass on the running app.

## React Native / Expo
RN has no DOM/ARIA — use its accessibility API:
1. **`accessible` + `accessibilityLabel`** on every meaningful touchable; **`accessibilityRole`**
   ("button", "header", "link", "image", …); **`accessibilityState`** ({disabled, selected, checked}).
2. **`accessibilityHint`** for non-obvious actions; group related elements with `accessible={true}`
   on the parent so the screen reader reads them as one.
3. **Touch targets** ≥ 44×44 pt (iOS) / 48×48 dp (Android); adequate spacing.
4. **Dynamic type / font scaling** — don't hard-cap text; test with OS large-font settings.
5. Test on the **real screen reader**: VoiceOver (iOS) and TalkBack (Android) — not just visually.
   (See the `react-native` skill for platform run/debug specifics.)

## Review mode (a change is in front of you)
Grep the diff/components for frequent offenders and report `file:line → issue → fix`, most-severe
first: `onClick`/`onPress` on non-interactive elements, inputs without labels, `outline:none`,
missing `alt`, icon buttons without a name (web); touchables without `accessibilityLabel`/`Role`,
tiny touch targets (RN). Separate blocking (unusable by keyboard/SR) from advisory (contrast nits).

## Notes
- Automated tools catch ~30–40% of issues — flag that keyboard + screen-reader manual checks are
  still needed; a green axe run doesn't mean "accessible".
- WCAG evolves; for a specific criterion, confirm against the current `w3.org/WAI/WCAG22/quickref`
  rather than asserting from memory (per VERSIONING.md's "date your knowledge" principle).
