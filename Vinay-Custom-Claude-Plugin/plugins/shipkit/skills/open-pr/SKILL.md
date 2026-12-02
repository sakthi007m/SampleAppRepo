---
name: open-pr
description: Compose and open a pull request — gather review/security/test verdicts into a clean PR body (per GIT.md), push the branch, open the PR via the repo's host (gh for GitHub, az for Azure DevOps). Use for "open a PR", "raise a PR", or after a story/fix is reviewed and verified. Confirms before pushing.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, AskUserQuestion, TodoWrite
---

# Open PR (compose + raise the pull request)

Follow `${CLAUDE_PLUGIN_ROOT}/GIT.md` (no AI/attribution trailers, no secrets, value-framed message,
ticket ref) and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, advisory, confirm before shared-state
actions). A PR is **outward-facing** — never push or open it without an explicit go-ahead.

## Step 1 — Preflight (don't open a PR that shouldn't exist yet)
```bash
git status --short && git branch --show-current
git remote -v | head -1                 # detect host: github.com → gh, dev.azure.com → az
git log --oneline origin/HEAD..HEAD 2>/dev/null || git log --oneline -10   # commits to ship
```
Check, stop if any fails:
- **On a feature branch, not main/master.** On the default branch → create one first (per GIT.md),
  asking for a name or deriving it from the ticket/change.
- **No secrets in the diff** (`git diff` — scan for keys/tokens/.env). GIT.md: stop and tell the user
  if found; don't rely on the hook.
- **Reviewed + verified?** If this came through `start-story`, gather the reviewer / security-reviewer
  / a11y-reviewer / tester verdicts to fold into the body. If not, say so — offer to run the
  `reviewer` (+ `tester`) first, or proceed if the user says it's ready.

## Step 2 — Compose the PR body (per GIT.md)
Draft from the actual change + the verdicts you have — don't pad:
- **Title** — subject-line style, imperative, with the ticket ref: `feat: add vessel filter (ABC-123)`.
- **Body** (scannable bullets):
  - *What it enables* — 2–5 bullets framed by project value, not debugging narration.
  - *How verified* — what the tester ran and the outcome (or `unverified: <why>`).
  - *Review* — one line: review clean / accepted nits; security + a11y status if those ran.
  - `Refs:` the ticket (don't invent one).
- **No AI/attribution trailers.** Reads like a developer wrote it.
Show the draft and **confirm** before pushing (AskUserQuestion: open / edit / draft-PR / cancel).

## Step 3 — Push + open (only after confirmation)
Push the branch, then open the PR with the detected host's CLI:
- **GitHub:** `git push -u origin <branch>` → `gh pr create --title "…" --body "…" [--draft]`
  (`--draft` for WIP; `gh pr ready` later). Return the URL (`gh pr view --web` if wanted).
- **Azure DevOps:** `git push -u origin <branch>` → `az repos pr create --title "…" --description "…"
  [--draft] --work-items <id>`. Return the URL.
- **Other host / no CLI:** push the branch, give the user the "create PR" URL the push output prints
  (or the host's compare URL). Don't fail silently — say what you did and what's left to them.

## Step 4 — Report
Terse: PR URL, title, target branch, draft-or-ready, and CI/checks status if visible
(`gh pr checks`). Note anything left unverified. Leave the `investigations/` work-log entry if the
story didn't already.

## Notes
- **Confirm before the push** — the outward-facing, hard-to-fully-undo step; everything before it is
  local and safe.
- Never `--no-verify` / bypass hooks unless the user explicitly asks.
- Don't merge the PR — opening it is the job; merging is the user's call (and often a protected-branch
  gate). Point them at `git-github` for merge/ruleset specifics.
