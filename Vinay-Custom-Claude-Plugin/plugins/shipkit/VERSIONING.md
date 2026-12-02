# Version-awareness contract (shared by all shipkit reference skills)

Every reference skill (`react-web`, `nextjs`, `react-native`, `expo`, `mobile-release`,
`git-github`, `ci-cd`) carries a **dated baseline** of facts. **The baseline is a starting point,
not the truth** — the truth is the version the target project actually has installed. This contract
closes that gap (per `ENGINEERING.md`: never guess, validate against code/docs).

The installed project may be **older or newer** than the baseline. Asserting a baseline fact against
a mismatched project is the exact failure this prevents (e.g. telling an Expo SDK 50 project "the New
Architecture is mandatory" — it isn't, there).

## The protocol: Detect → Match → Fetch → Advise
Run before any version-specific guidance. Cheap; do it silently, surface only the result.

### 1. Detect the installed version (from the project, not memory)
Read the real pins in the target repo. Use the right source for the topic:

| Topic | Where the version actually lives |
|---|---|
| React | `package.json` → `dependencies.react`; lockfile for the resolved version |
| Next.js | `package.json` → `dependencies.next`; `next.config.*` for enabled flags |
| React Native | `package.json` → `dependencies.react-native`; `Podfile.lock` (iOS resolved) |
| Expo SDK | `package.json` → `dependencies.expo`; `app.json`/`app.config.*`; `eas.json` |
| Vite / React Router / TanStack Query | `package.json` for each dep |
| Node / package manager | `.nvmrc`, `engines`, `packageManager` field, lockfile type |
| Android / iOS targets | `android/build.gradle` (`compileSdk`/`targetSdk`), `ios/Podfile` platform, `app.json` |
| CI actions | `.github/workflows/*.yml` — the `uses:` pins already in the repo |

Prefer the **lockfile's resolved version** over the `package.json` range (`^18.2.0` is a range;
the lockfile says what's actually installed). If there's no project (a greenfield question), say
so and advise for the current stable — but name the version you're assuming.

### 2. Match against the baseline
- **Within the skill's stated baseline range** → apply the skill's guidance directly. Say the
  version you detected so the user can see it matched.
- **Outside the range (older, newer, or a version the skill doesn't mention)** → do NOT apply the
  baseline blindly. Go to step 3.

### 3. Fetch that version's docs before advising
When the detected version is outside the baseline, **fetch the official docs for that specific
version** (WebFetch/WebSearch) and base your answer on them, not on the skill's baseline:
- Next.js: `nextjs.org/docs` (version selector) / the release blog for that major.
- React: `react.dev` / the version's release notes.
- React Native: `reactnative.dev/docs/<version>` (the docs are versioned) + the release blog.
- Expo: `docs.expo.dev` (SDK version selector) — SDK↔RN↔React mapping is per-SDK.
- Stores / GitHub Actions: the official page, which is living — re-check current requirements.

Then say what you did: *"Your project is on Expo SDK 50; my baseline is 57, so I checked the SDK 50
docs — there, the New Architecture is opt-in, not mandatory."* One line. That honesty is the point.

### 4. Advise for the detected version
Match the version in front of you. Baseline command wrong for their version → use theirs. Couldn't
confirm (no network, ambiguous pin) → flag `Needs-validation`, say what you'd check and where.

## Rules
- **Detected version wins, always.** The baseline just makes common cases fast — not a reason to skip detection.
- **Never state a version-specific command/behaviour without knowing the target's version** — that's
  guessing (forbidden). "It depends; you're on X, so…" is the correct shape.
- **Date your knowledge.** Baselines are labelled "current as of <date>"; past that, re-check.
- **Offline fallback:** can't fetch → don't invent. Give version-neutral guidance, state the baseline
  as "as of <date>, may differ on yours", mark `Needs-validation`.
