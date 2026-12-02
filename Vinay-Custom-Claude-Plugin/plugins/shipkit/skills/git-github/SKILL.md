---
name: git-github
description: Git/GitHub workflow reference — GitHub Flow branching, Conventional Commits, PR hygiene, protected branches/rulesets, CODEOWNERS, gh CLI. Use when structuring branches/commits/PRs or setting up repo protections. Complements GIT.md commit rules (no AI trailers, no secrets) as the broader workflow reference.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# Git & GitHub — best-practice reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`.
**Commit-message rules and safety live in `${CLAUDE_PLUGIN_ROOT}/GIT.md`** (no AI/co-author
trailers, never commit secrets, value-framed bullet messages) — this skill is the surrounding
workflow. **Detect the repo's actual convention first** (`git log --oneline -20`, `git remote -v`,
existing PRs, `.github/`) per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md` — match the team, don't
impose. Baseline **current as of 2026-07**.

## Branching — GitHub Flow (default recommendation)
`main` always deployable → short-lived feature branch → PR → review → merge → **delete branch**.
One branch per unrelated change. git-flow (long-lived develop/release branches) is heavyweight and
mostly legacy — reserve it for versioned/multi-release software. If the repo uses a different
model, follow theirs.

## Commits — Conventional Commits 1.0.0
`type(scope)!: description`, optional body + footer. Types: `feat`, `fix`, `docs`, `style`,
`refactor`, `test`, `chore`, `ci`, `build`, `perf`. Breaking = `!` after type/scope or a
`BREAKING CHANGE:` footer. SemVer map: `fix`→PATCH, `feat`→MINOR, breaking→MAJOR. Drives automated
changelogs. **But defer to `GIT.md` + the repo's own log** — if the team doesn't use type prefixes,
match them, and never add AI attribution trailers.

## PR hygiene
- Small, focused PRs; descriptive title (often conventional-commit style); link the issue/ticket.
- Draft PRs for WIP (`gh pr create --draft`, `gh pr ready` when done).
- Squash-merge for a clean history (if that's the repo's norm).

## Repo protection
- **Rulesets** are now GitHub's preferred mechanism over classic branch-protection rules (they
  layer, support bypass lists, are more flexible). Both cover: required status checks (strict =
  branch up-to-date), required approving reviews, required **code-owner** review, linear history,
  push restrictions.
- **CODEOWNERS** (`.github/CODEOWNERS`): path globs → owners; pair with "require code-owner review".

## gh CLI (common)
- PRs: `gh pr create [--draft] [--fill]`, `gh pr ready`, `gh pr checkout <n>`, `gh pr view [--web]`,
  `gh pr diff`, `gh pr review --approve|--comment -b "…"|--request-changes`, `gh pr checks`,
  `gh pr merge --squash --delete-branch`.
- Actions: `gh workflow run <file> [--ref] [-f k=v]`, `gh run list`, `gh run watch`.

## Rules of thumb
- Per `GIT.md`: commit only when asked; branch first if on `main`/`master`; never push/force-push/
  open a PR without explicit go-ahead; never `--no-verify` unless the user asks.
- Detect before asserting — ticket format, branch model, and merge style are the repo's, not
  a default you supply.
