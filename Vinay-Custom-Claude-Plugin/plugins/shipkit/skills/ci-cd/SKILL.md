---
name: ci-cd
description: CI/CD with GitHub Actions for JS/React/RN/Expo — workflow syntax, a lint→typecheck→test→build pipeline, dependency caching, EAS Build in CI, secrets/OIDC. Use when writing/reviewing Actions workflows or wiring mobile builds/submissions into CI. Detects the action versions already pinned in the repo first.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# CI/CD (GitHub Actions) — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md`, `${CLAUDE_PLUGIN_ROOT}/STYLE.md`, and
`${CLAUDE_PLUGIN_ROOT}/GIT.md` (secrets never in the repo).
**First, per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`, read the repo's existing `.github/workflows/*`**
— match the action versions and patterns already pinned there; don't downgrade or churn them.
Action majors advance; baseline **current as of 2026-07**.

## Baseline action versions (as of 2026-07)
`actions/checkout@v6`, `actions/setup-node@v6`, `actions/cache@v5` (v4 valid; **v3 and earlier are
dead** since the cache-service v2 migration — flag any `@v3` as broken). Verify against the repo and
the Marketplace before pinning newer.

## Workflow essentials
```yaml
name: CI
on:
  push: { branches: [main] }
  pull_request:
concurrency:                     # cancel superseded runs on the same ref
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true
permissions:                     # least privilege for GITHUB_TOKEN
  contents: read
jobs:
  verify:
    runs-on: ubuntu-latest       # jobs run in parallel; order with `needs:`
    strategy:
      matrix:
        node-version: [20, 22]
    steps:
      - uses: actions/checkout@v6
      - uses: actions/setup-node@v6
        with:
          node-version: ${{ matrix.node-version }}
          cache: npm             # yarn/pnpm need this explicitly; npm auto-caches when
                                 # package.json has packageManager/devEngines
      - run: npm ci
      - run: npm run lint
      - run: npm run typecheck   # or: npx tsc --noEmit
      - run: npm test
      - run: npm run build
```
- Sequence/gate jobs with `needs:`; `if:` for conditionals; expose values via `outputs`.
- Caching: prefer `setup-node`'s built-in `cache:`; use `actions/cache@v5` for arbitrary paths.

## Mobile / Expo in CI
- **EAS Build (Expo):** store an `EXPO_TOKEN` repo secret, then:
  ```yaml
  - uses: expo/expo-github-action@v8
    with: { eas-version: latest, token: ${{ secrets.EXPO_TOKEN }} }
  - run: eas build --platform all --profile production --non-interactive --no-wait
  ```
  `--no-wait` returns immediately so you don't burn CI minutes on the cloud build. Submission
  and store credentials → see `mobile-release` + the `expo` skill.
- **Bare/non-Expo RN:** CI builds use Gradle (`build-android`) / Fastlane directly with the keystore
  + signing secrets from `mobile-release`.

## Secrets
- Reference via `${{ secrets.NAME }}` (masked in logs); non-secret config via `${{ vars.NAME }}`.
- **Environment secrets** for per-environment (staging/prod) values + required reviewers on deploys.
- Scope `GITHUB_TOKEN` with `permissions:` (least privilege).
- **Prefer OIDC** for cloud deploys (short-lived tokens; no long-lived cloud keys as secrets).
- Never echo a secret or write it to an artifact/log (per `GIT.md`).

## Before you advise
Read the repo's current workflows and match their style/versions. If asked to add store submission,
confirm the credentials exist as secrets first — don't scaffold a pipeline referencing secrets
that were never created. Verify the pipeline actually runs (push a branch / `gh run watch`), don't
assume green.
