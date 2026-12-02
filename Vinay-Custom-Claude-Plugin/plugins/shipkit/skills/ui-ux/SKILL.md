---
name: ui-ux
description: Design and critique user interfaces — the thinking process before pixels (who, what job, what state), layout and hierarchy, spacing and type scales, color systems and when a color choice is wrong, component API design, empty/loading/error states, forms, responsive behavior, motion, and ruthless simplification of cluttered screens. Carries the durable method and defers component-library specifics to the detected stack via learn. Use for "design this screen", "why does this look off", "pick our colors", "simplify this UI", "review this design", "what states am I missing". Detects the design system, tokens, and component library already in the repo first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# UI/UX (design the screen, then justify every choice)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` ("should we build this?", tradeoffs, first-principles)
and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English). This skill carries the **durable
method** — how to think about a UI, and the standards that don't go stale. For **library specifics**
(this MUI prop, that shadcn component, Tailwind's current class names), detect what's installed and
route to `learn`. **Method here; current facts via `learn`.** Pairs with `a11y` (accessibility is not
optional and is reviewed there), `react-web`/`react-native`/`dotnet` (implementation), `pwa` and
`desktop` (installed-app UI), and `i18n` (layouts that survive translation and RTL).

## Step 0 — Detect the design system before proposing anything
**The strongest design decision is the one already made.** Never invent a palette, spacing scale, or
component when the repo has one. Detect, then say what you found in one line:

| What | Where |
|---|---|
| Tokens / theme | `tailwind.config.*`, `theme.*`, `tokens.*`, CSS custom properties in a global stylesheet, `styled-components` theme |
| Component library | `package.json` — mui, chakra, antd, mantine, radix, shadcn (`components/ui/`), react-native-paper, nativewind |
| Existing components | `components/`, `ui/`, `design-system/` — read 2–3 before writing a new one |
| Design source | Figma links in the README or tickets → the Figma tools if connected |
| Brand constraints | A brand doc, existing marketing site, logo colors |

If tokens exist, **use them**. Proposing hex values into a tokenized codebase is a review finding,
not a design.

## The thinking process — before any pixel
Answer these four in a line each. Skipping them is how screens end up cluttered and redesigned twice.

1. **Who is this for, and what job are they hiring this screen to do?** One primary job per screen.
   If you can't name it, the screen doesn't know either.
2. **What's the one thing they must see or do?** That's the visual priority. Everything else is
   secondary by definition — and secondary things must *look* secondary.
3. **What do they already know / have?** Reuse their mental model and the app's existing patterns.
   A novel interaction has to earn its learning cost.
4. **What can go wrong?** Empty, loading, error, partial, offline, too-much-data, no-permission.
   These are not edge cases; they're most of the real usage (see States below).

Then design **content-first**: real text, real names, real numbers, longest plausible string. Lorem
ipsum hides every layout bug you'll ship.

## Hierarchy — the core skill
Users scan; they don't read. Hierarchy tells them where to look. Build it with, in order of strength:

**Size → weight → color/contrast → spacing → position.**

- **One primary action per view.** One filled button. Everything else is secondary/ghost/text. Three
  competing primary buttons means none of them is primary.
- **Group related things and separate unrelated ones** — proximity does more work than borders.
  Whitespace is the cheapest, most-ignored design tool; a cluttered screen is nearly always a
  spacing-and-grouping problem, not a "needs more design" problem.
- **Alignment creates calm.** Pick a grid and hold it. Ragged left edges read as broken.
- **Limit the type scale** — 4–6 sizes total, from one scale (e.g. 12/14/16/20/24/32). Arbitrary
  sizes are the fastest way to look unprofessional.
- **Body text 16px minimum** on web (mobile browsers zoom below that), line-height ~1.5, and a
  **measure of 45–75 characters** — full-width paragraphs are genuinely hard to read.
- **Spacing from a scale**, not arbitrary numbers — a 4 or 8px base (4/8/12/16/24/32/48/64). Consistent
  spacing is most of what "polished" means.

## Color — a system, with reasons
Color carries meaning; picking by taste alone produces a UI that can't scale or be read.

**Build the smallest system that works:**
- **Neutrals do most of the work** — a ramp of 8–10 greys for text, borders, surfaces, and disabled
  states. Most of a good UI is neutral.
- **One brand/primary color**, used sparingly for the primary action and key emphasis. A color used
  everywhere emphasizes nothing.
- **Semantic colors** — success, warning, danger, info. Fixed meanings, used consistently. Danger is
  for destructive and irreversible, not for "important".
- **Each color needs a ramp, not one value** (a hue at ~5–10 lightness steps) so you have hover,
  active, subtle-background, and border variants that actually belong together.

**The rules that make it correct, not just pretty:**
- **Contrast is a requirement, not a preference** — WCAG AA: **4.5:1** for body text, **3:1** for large
  text and meaningful UI boundaries/icons. Check it; don't eyeball it. Light grey on white is the most
  common real accessibility failure shipped. Details and review → `a11y`.
- **Never encode meaning in color alone** — red/green is invisible to ~8% of men. Pair color with an
  icon, label, or shape. A red-only "error" field fails a large group of users.
- **Design dark mode as its own thing**, not an inversion. Pure black is harsh — use a dark grey
  surface; reduce saturation (bright colors vibrate on dark); elevation is shown by *lighter*
  surfaces, not shadows.
- **Prefer perceptual color spaces** (OKLCH/HSL) when generating ramps — equal numeric steps in HEX
  are not equal *perceptual* steps, which is why hand-picked ramps look uneven.
- **Test on a real screen at real brightness**, and check the design against a colorblind simulation.

## States — the part that gets skipped and then becomes a bug
Every data-driven component needs all of these designed, not just the happy path:

| State | What it must do |
|---|---|
| **Empty (first use)** | Explain what goes here and give the action to start. Not a blank box. This is a teaching moment. |
| **Empty (no results)** | Different from first-use — say what was searched and offer to clear filters. |
| **Loading** | Skeletons matching the eventual layout beat spinners (no layout shift). Show it only past ~300ms to avoid flicker. |
| **Partial / streaming** | Show what's arrived; don't block everything on the slowest piece. |
| **Error** | What went wrong in plain words + what to do next + a retry. Never a raw stack trace or "Error 500". |
| **Offline / stale** | Say the data is stale and when it was fetched. |
| **No permission** | Explain, don't just hide — a mysteriously missing button generates support tickets. |
| **Success / after-action** | Confirm what happened, and offer undo for anything destructive. |

**Prefer undo over confirm.** A confirmation dialog on every action trains people to click through
them; an undo affordance is faster and safer. Reserve confirmation for the genuinely irreversible.

## Forms — where most UX pain concentrates
- **Ask for the minimum.** Every field costs completion rate. Justify each one.
- **One column**, labels **above** fields (fastest to scan and works on mobile). Placeholder text is
  **not** a label — it vanishes on focus and fails accessibility.
- **Validate at the right moment** — on blur for a field, not on every keystroke (which yells at
  someone mid-typing). Re-validate on submit.
- **Errors go next to the field**, say what's wrong *and how to fix it* ("Password needs 8+
  characters", not "Invalid"). Summarize at the top for long forms and move focus there.
- **Never clear what the user typed** on error. Losing input is unforgivable.
- **Right input types and autocomplete attributes** — mobile keyboards and password managers depend on
  them. Free wins.
- **Disable the submit button only while submitting**, not to enforce validation — a disabled button
  with no explanation is a dead end.

## Responsive & platform
- **Design the small screen first** — it forces priority decisions; scaling up is easy, down is not.
- **Breakpoints follow the content**, not device names. Break where the layout stops working.
- **Touch targets ≥ 44×44px** with spacing; fingers are imprecise and thumbs reach the bottom.
- **Respect platform conventions** — iOS and Android navigation, back behavior, and system fonts
  differ. Don't ship an iOS UI on Android (`react-native`).
- **Test with real content at real widths**, including long names and translated strings (German and
  Arabic will break a tight layout — `i18n`, and RTL is a mirror, not a text direction).

## Motion
- **Motion must mean something** — show a relationship, direction, or state change. Decoration is
  noise.
- **Fast:** 150–250ms for most transitions. Slower feels laggy; anything over ~400ms is in the way.
- **Ease out** for entering, ease in for exiting.
- **Animate cheap properties** (`transform`, `opacity`); animating layout properties causes jank
  (`performance`).
- **Honor `prefers-reduced-motion`** — it's an accessibility requirement, and motion causes real
  physical discomfort for some people.

## Simplification — the highest-value review pass
When asked to "clean this up", or when a screen feels heavy, run this in order:

1. **Remove.** What can be deleted outright? Unused options, redundant labels, decorative dividers,
   duplicate actions. Removal beats rearranging.
2. **Defer.** What can move behind a "more", a second step, or a detail view? Progressive disclosure —
   show the 80% case, hide the rest.
3. **Group.** What belongs together? Fewer, larger visual blocks read faster than many small ones.
4. **Unify.** Are there three button styles, four greys, and two spacing rhythms? Collapse to one set.
   Inconsistency reads as "unfinished" even when nothing is wrong.
5. **Rewrite the words.** Shorter, plainer labels shrink the UI for free. Most "too cluttered" screens
   are really "too wordy". Cut jargon; use the user's vocabulary.
6. **Only then, restyle.** Visual polish on a badly-prioritized screen is lipstick.

> **The test:** can a first-time user name the primary action within 3 seconds? If not, hierarchy is
> the problem — not the color palette.

## Component API design (when building the component, not just the screen)
- **Composition over configuration** — a component with 14 boolean props should be several components.
- **Sensible defaults**, so the common case needs no props.
- **Controlled/uncontrolled**: pick deliberately and document which.
- **Don't leak layout outward** — a component shouldn't set its own margins; let the parent space it.
- **Forward refs and pass through the rest of the props** so it composes with the platform.
- Accessibility is part of the API — labels, roles, and keyboard behavior belong in the component,
  not bolted on per use (`a11y`).

## Reviewing a UI — the checklist
Report as `file:line → problem → fix`, most severe first:
1. Is the **primary action** obvious and singular?
2. Are all **states** handled (empty/loading/error/no-permission)?
3. **Contrast and color-only meaning** — does it pass AA? (→ `a11y` for the full pass)
4. **Keyboard and focus** — can it be used without a mouse? Is focus visible? (→ `a11y`)
5. **Tokens** — are hardcoded colors/spacing bypassing the design system?
6. **Consistency** — does it match sibling screens' patterns, or invent new ones?
7. **Real content** — does it survive long strings, zero items, and 10,000 items?
8. **Touch targets and responsive behavior** at the smallest supported width.
9. **Copy** — plain, specific, actionable? Errors that say what to do?

## Guardrails
- **Detect and use the existing design system.** Inventing parallel tokens is a defect.
- **Never assert a library's current API from memory** → `learn`, cite source + date.
- **Contrast and color-independence are non-negotiable** — they're correctness, not taste. Deeper
  review → `a11y`.
- **Justify every choice** against a named reason (the job, hierarchy, a token, a standard) — never
  "it looks better". If you can't name the reason, it's a preference; say so.
- **Advisory** — propose, show the tradeoff, let the team decide. Confirm before rewriting UI files.
- **Right-size** — say plainly when a redesign isn't warranted and three deletions would fix it.
