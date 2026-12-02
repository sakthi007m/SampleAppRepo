---
name: performance
description: Frontend/mobile performance — a diagnostic method (measure → reproduce on real conditions → profile to find the ACTUAL bottleneck → fix the biggest thing → re-measure → explain it) plus the fix catalog — Core Web Vitals (LCP/INP/CLS), bundle analysis + code-splitting, render perf (re-renders, memoization, virtualization), image/font loading, RN startup/list/animation perf. Use for "it's slow", "why is this slow", "reduce bundle size", "improve Web Vitals", "too many re-renders". Profiles before optimizing; explains the fix + tradeoff so the team learns.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# Performance — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (**measure → optimize → re-measure**; never guess a
hotspot) and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. Detect the stack first (`VERSIONING.md`) — web vs RN
perf tools and levers differ. **Rule: profile first.** An unmeasured optimization is a guess that
often adds complexity for no gain (second-order cost).

## The diagnostic loop — find the bottleneck before touching code
Performance work is a *diagnosis*, not a checklist. Run this loop; the catalog below is the menu of
fixes you reach for **only after** profiling points at one. Optimizing without this is guessing.

1. **Define the target + baseline.** What's slow, for whom, by how much? Pick the **metric** (LCP,
   INP, TTI, frame rate, a specific interaction's ms) and **measure the current number**. No baseline
   → you can't prove a fix. State it.
2. **Reproduce under realistic conditions.** Throttle CPU/network (DevTools), test on a mid/low-end
   device (not your dev machine — the #1 way perf bugs hide), production build (dev is slower and
   lies), real data volume. A bug that only shows on a cheap Android is still the bug.
3. **Profile to localize — measure, don't theorize.** Get the flame/trace and find where the time
   actually goes: Chrome DevTools Performance panel (long tasks, main-thread), React DevTools Profiler
   (what re-renders + why), bundle analyzer (what's heavy), Lighthouse (Vitals), RN DevTools/Flashlight
   (startup/JS thread), Reanimated/systrace (UI thread). **The bottleneck is almost never where you'd
   guess** — let the profile decide.
4. **Form one hypothesis** ("LCP is late because the hero image isn't preloaded and blocks on a
   render-blocking font") — tie it to a number in the profile, not a hunch.
5. **Fix the one biggest thing** (Pareto — one dominant cost usually explains most of it). Change one
   lever at a time so cause↔effect stays legible.
6. **Re-measure vs the baseline.** Did the metric actually improve, no regression elsewhere? If not,
   revert and loop back to profiling — don't stack speculative "optimizations." Log the before/after.
7. **Explain it** (see below) so the team learns, not just the machine.

**Explain the fix (output for the team, not just the diff):** for each optimization, say — *what it
was* (the measured cost + root cause), *what changed* (the lever), *the result* (before → after
number), and *the tradeoff* (memoization adds complexity; code-splitting adds a loading state; caching
risks staleness). A fix nobody understands can't be maintained. This is the "suggest & explain" a
reviewer/lead needs.

## Web — Core Web Vitals (the user-facing metrics)
- **LCP** (loading, target < 2.5s) — largest element paints fast: preload the hero image/font,
  server-render or stream above-the-fold, avoid render-blocking JS/CSS.
- **INP** (interactivity, < 200ms) — replaced FID in 2024. Long tasks block input; break them up,
  defer non-critical JS, avoid heavy synchronous work in handlers.
- **CLS** (visual stability, < 0.1) — reserve space: explicit `width`/`height` on images, avoid
  inserting content above existing content, use `font-display: optional/swap` deliberately.
Measure with Lighthouse / PageSpeed / `web-vitals` lib / Chrome DevTools Performance panel + real
field data (CrUX), not just lab numbers.

## Web — bundle size
- **Analyze** before cutting: `next build` output / `vite build` + `rollup-plugin-visualizer` /
  `source-map-explorer` / `@next/bundle-analyzer`. Find the actual heavy modules.
- **Levers:** route-based code-splitting (`dynamic()` / `React.lazy` + `Suspense`), tree-shakeable
  imports (import the member, not the whole lib — e.g. `lodash-es`/per-method), replace a heavy dep
  with a lighter one, defer/lazy non-critical widgets. Ship less JS beats optimizing JS.

## Web — render performance
- **Find** with React DevTools Profiler ("Highlight updates" / flamegraph) — see what re-renders and
  why. Don't memoize blind.
- **Fix root cause:** unstable props (new object/array/fn each render → `useMemo`/`useCallback`, or
  lift/restructure), context that re-renders all consumers (split contexts, or a selector store like
  Zustand), big lists (virtualize with TanStack Virtual / `react-window`).
- **React Compiler (React 19+, if enabled)** auto-memoizes — stop hand-writing most `useMemo`/
  `useCallback`; check whether it's on before adding manual memo (see `react-web`).

## React Native
- **Startup (TTI):** enable Hermes; lazy-require heavy modules; trim work before first render; measure
  with the RN startup markers / Flashlight. New Architecture (see `react-native`) changes the picture.
- **Lists:** prefer **FlashList** (Shopify) or a well-configured `FlatList` (`keyExtractor`,
  `getItemLayout`, `windowSize`, `removeClippedSubviews`) over `.map()` in a `ScrollView`.
- **Animations/gestures:** run on the UI thread — Reanimated worklets + Gesture Handler; avoid
  animating layout on the JS thread. Profile with the RN DevTools / Flipper / systrace.
- **Images:** `expo-image` or FastImage (caching), right-sized assets.

## Before you advise
State the metric you're targeting and **how you'll measure it before/after**. Detect the framework
version (caching/render defaults change across majors — `VERSIONING.md`) and confirm any version-
specific claim against current docs. Report perf findings as `where → measured cost → fix → expected
gain`; flag anything unmeasured as `Needs-validation`.
