---
name: i18n
description: Internationalize and localize a frontend/mobile app, and make it region-aware — translation, plurals/gender, RTL, dates/numbers/currency, locale detection, and per-region behavior (data residency, rollout, legal/config). Carries the durable i18n METHOD and defers library specifics + locale data to the detected stack / learn. Use for "add i18n / translations", "support Arabic/RTL", "localize", "multi-region", "region-aware", "format dates/currency per locale". Detects the installed i18n library first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# i18n (internationalization + region-aware behavior)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`, and
`${CLAUDE_PLUGIN_ROOT}/VERSIONING.md` (**detect the installed i18n library first** — the API differs).
Two related but distinct jobs: **i18n** (make the app *translatable/localizable*) and **region-aware**
(behave differently by region — residency, rollout, legal, currency). Say which the task needs.

## Step 0 — Detect what's there
Grep for the i18n stack before advising: `react-i18next`/`i18next`, `next-intl`/`next-i18next`,
`react-intl` (FormatJS), `expo-localization` + `i18n-js`, or none. Also the locale source (JSON files?
a TMS like Lokalise/Phrase?) and current locales supported. Match the project; don't impose a library.

## The i18n method (library-agnostic)
- **Externalize every user-facing string.** No hardcoded copy in components — keys → locale files.
  Grep for literal JSX text as the gap. A string in code is a string you can't translate.
- **Never concatenate translated fragments.** Word order differs across languages — use full
  templated messages with named placeholders (`"Hello, {name}"`), not `t('hello') + name`.
- **Plurals & gender via ICU/plural rules**, not `if (n===1)` — languages have 1–6 plural forms.
  Let the library's ICU MessageFormat handle it.
- **Locale-aware formatting** — dates, numbers, currency, units via `Intl.*` (DateTimeFormat,
  NumberFormat, RelativeTimeFormat) or the lib, **never hand-rolled**. Currency = amount **and** the
  currency code + locale (₹1,00,000 vs $100,000 — grouping differs too).
- **RTL from the start.** Arabic/Hebrew/Farsi flip layout — use logical CSS properties
  (`margin-inline-start`, not `margin-left`), `dir="rtl"`, and on RN `I18nManager` / logical props.
  Retrofitting RTL later is expensive; design bidi-safe now. Mirror icons/chevrons that imply direction.
- **Locale detection & fallback** — detect from device/browser/user-pref, always have a fallback
  chain (`fr-CA → fr → en`), and let the user override. Persist the choice.
- **Pluggable to a TMS** — structure keys so translations can be managed/exported (namespaces, no
  logic in keys). Missing-key handling: visible in dev, graceful fallback in prod.
- **Don't ship every locale's data to every user** — lazy-load locale bundles (bundle-size ties to
  `performance`); a user in France doesn't need the Japanese bundle upfront.
- **Test pseudo-localization** — expand strings (German is ~30% longer) and RTL early to catch
  truncation/overflow before real translations arrive.

## Region-aware behavior (beyond translation)
Locale ≠ region. A user can be `en-US` locale but in the EU region. Separate them:
- **Data residency** — which region the user's data must live in (drives vendor region choice —
  see `integrations`/`compliance`). Legal, not cosmetic.
- **Regional rollout** — release/enable features per region (store availability, pre-register per
  country, staged rollout by geo — see `mobile-release`); feature flags keyed by region.
- **Legal/config per region** — consent banners (GDPR in EU), age gates, tax/currency, content
  restrictions, required disclosures. Drive from config, not scattered `if (region===…)`.
- **Region detection** — from account/billing/IP/store-front, not just device locale; let it be
  explicit where legally required. Don't infer legal region from language.

## Applying it
1. State whether it's i18n, region-aware, or both. Detect the stack (Step 0).
2. For a new setup: recommend the library that fits the stack (fetch current API via `learn` if
   outside the version baseline), wire detection + fallback + one non-English + one RTL locale to prove it.
3. For an existing app: gap-check — hardcoded strings, concatenation, non-`Intl` formatting, missing
   RTL, no fallback. Report by impact, cite `file:line`.

## Guardrails
- **Detect the installed i18n lib first** — don't assume react-i18next; match the repo (`VERSIONING.md`).
- **Region/residency is a compliance surface** — for regulated data route to `compliance`; wrong region = legal risk.
- **RTL and formatting are correctness, not polish** — a mis-formatted currency or broken RTL layout is a bug.
- **Fetch locale/legal specifics** (a country's consent rule, a store's per-region policy) via `learn` — don't guess.
- Advisory: propose the approach + tradeoffs; confirm before adding a library or restructuring locale files.
