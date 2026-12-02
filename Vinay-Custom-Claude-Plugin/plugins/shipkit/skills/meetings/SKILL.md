---
name: meetings
description: Draft meeting updates and work summaries from your real work — daily standup, weekly status, demo/show-up prep, team sprint retro, OR an ad-hoc "what did I do today / yesterday / on <date>" query. Sourced from your local working changes (uncommitted diff), recent commits, and GitHub PRs. Use for "write my standup", "weekly status", "prep the demo", "run the retro", "what did I work on yesterday", "my changes on July 14". Prints ready-to-paste markdown; never invents work.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, AskUserQuestion
---

# Meetings (turn real work into meeting updates & work summaries)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English to the user, structured output, never
fake certainty). Goal: draft the recurring team rituals **and** answer casual "what did I do on
<date>" questions **from evidence** — the user's own git state and PRs — so nobody hand-writes a
standup or hunts through commits before a meeting.

**Hard rule — evidence only.** Every line you output maps to a real commit, PR, or working-tree
change. If you can't source it, don't write it. When something is ambiguous (is this a blocker? what
sprint window?), *ask* per STYLE.md rather than guess. Blockers especially are not inferable from
git — ask the user or mark them `(none detected — add any manually)`.

## Modes
Detect from the user's words. **Two families:** structured *meeting* modes, and a free-form
*date query*. If it's clearly one of the meetings, use it; if it's a plain "what did I do <when>",
use `adhoc`; if truly unclear, ask (2–4 options).

| Mode      | Trigger words                                   | Window                | Output |
|-----------|-------------------------------------------------|-----------------------|--------|
| `standup` | standup, daily, "what am I doing today"         | since yesterday       | Did · Doing · Blockers |
| `weekly`  | weekly, status report, this week                | last 7 days           | Shipped · In progress · Blockers · Next |
| `demo`    | demo, show-up, showcase, sprint review          | this sprint (ask)     | Per shipped feature: what + how to show |
| `retro`   | retro, retrospective, sprint retro              | this sprint (ask)     | Went well · Didn't · Action items |
| `adhoc`   | "what did I do/work on {today,yesterday,<date>,last week, on Jul 14, between X and Y}" | parse from the phrase | Plain summary of that window's work |

> **Not the code-`retro` skill.** That one promotes lessons into `CLAUDE.md`. This `retro` mode
> facilitates a *team* retrospective (people/process/action-items). Different output, different goal.

### Parsing the date window for `adhoc`
Turn the natural phrase into a git `--since`/`--until` pair. Resolve **relative to today's real
date** (check with `date +%F` if unsure — don't assume). Examples:
- "today" → `--since="today 00:00"`
- "yesterday" → `--since="yesterday 00:00" --until="today 00:00"`
- "on July 14" / "on 2026-07-14" → `--since="2026-07-14 00:00" --until="2026-07-15 00:00"`
- "last week" → `--since="7 days ago"`
- "between Monday and Wednesday" → the two explicit dates
If the phrase is genuinely unparseable (e.g. "recently"), ask for the exact day/range rather than guess.

## Step 1 — Gather evidence (one pass, all local + PR state)
Run these; tolerate missing `gh` (not installed / not a GitHub repo) — degrade to git-only and say so.

```bash
echo "=== identity & date & branch ===";  git config user.name; date +%F; git branch --show-current 2>/dev/null
echo "=== uncommitted (what I'm working on NOW) ===";  git status --short
echo "=== unstaged/staged diff summary ===";           git diff --stat; git diff --cached --stat
echo "=== commits in window (set --since/--until per mode) ==="
git log --since="1 day ago" --pretty="%h %s (%cr)" --author="$(git config user.name)" 2>/dev/null
echo "=== my open PRs ==="
gh pr list --author "@me" --state open  --json number,title,url,isDraft,updatedAt 2>/dev/null || echo "gh unavailable"
echo "=== my recently merged PRs ==="
gh pr list --author "@me" --state merged --limit 20 --json number,title,url,mergedAt 2>/dev/null || echo "gh unavailable"
```

Set the window per mode: `standup` → `--since="1 day ago"` (Mon → `"3 days ago"` to cover the
weekend — ask if unsure); `weekly` → `"7 days ago"`; `demo`/`retro` → the sprint start (**ask the
user the sprint window** — it's not in git); `adhoc` → the `--since`/`--until` you parsed above.
Filter PRs to the window with the JSON dates.

## Step 2 — Map evidence → sections (no invention)
- **Did / Shipped / (adhoc summary)** — merged PRs + commits in the window. Group by feature/area,
  not raw SHA list. Collapse `feat:`/`fix:` prefixes into plain phrasing ("Shipped the login
  rate-limiter" not "feat(auth): add rate limiter [a1b2c3]").
- **Doing / In progress** — the *uncommitted working changes* (`git status --short` files) + open
  non-draft PRs + your current branch's unmerged commits. This is the "local code changes we're
  working on" — name the actual files/areas being touched. (For a pure past-date `adhoc` query this
  may be irrelevant — include only if the user asked about "today" or current work.)
- **Blockers** — **ask.** Optionally surface hints (draft PRs stalled >Nd, a PR with failing
  `gh pr checks`, a `TODO(blocked)` in the diff) as *candidates*, but never assert a blocker.
  (Skip entirely for `adhoc` unless the user asked.)
- **Demo mode** — for each shipped feature: one line *what it does* + one line *how to show it*
  (route/screen/command to click through). Flag anything behind a flag or not yet merged.
- **Retro mode** — seed **Went well** from shipped PRs and any `investigations/` wins; seed
  **Didn't** from reverts, hotfixes, reopened PRs, long-lived branches, `investigations/` entries
  tagged as pain. Leave **Action items** mostly for the humans — propose at most 2–3 grounded ones.

## Step 3 — Print ready-to-paste markdown (chat only)
Output directly in chat, tight and copyable. No file writes (default). Example shapes:

```markdown
**Standup — <name> — <date>**
**Did:** <grouped, plain-English accomplishments>
**Doing:** <current files/branch/PR — the live work>
**Blockers:** <from the user, or "none">
```
```markdown
**Work on <date/range> — <name>**
- <plain-English thing you did, grouped by area>
- <…>
(no commits found in that window → say exactly that)
```

Keep it plain per STYLE.md — the user pastes this into Slack/standup, so no SHAs, no jargon, no
internal skill names. If evidence was thin (quiet day, no commits), **say so** — don't pad the update
to look busier than the work was.

## Guardrails
- **Never fabricate progress.** A thin day gets a thin update. Padding erodes trust in the tool.
- **Blockers come from the human.** Git can hint, not confirm. Ask.
- **Respect the window.** Don't pull last month's PRs into today's standup, or the wrong day into an
  `adhoc` query. Resolve dates against today's real date.
- **gh optional.** No GitHub / no `gh` → git-only update + a one-line note that PR data was skipped.
- **Read the user's git state transparently** (STYLE.md) — these are their files; name the reads.
