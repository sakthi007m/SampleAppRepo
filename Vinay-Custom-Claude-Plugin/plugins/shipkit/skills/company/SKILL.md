---
name: company
description: Maintain a company-level registry of projects — each repo's stack, defaults, conventions, and knowledge-source links (docs/wiki/design) — in one user-chosen file, so work can be aware of all the company's projects, not just the current repo. Use for "register this project", "what projects do we have", "company defaults", "where are the X docs". Keys/links only — never secret values.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, AskUserQuestion
---

# Company registry (be aware of all the company's projects)

Follow `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (advisory, confirm before writing) and
`${CLAUDE_PLUGIN_ROOT}/GIT.md` (**secrets: keys/links yes, values NEVER**). A Claude Code plugin acts
on one repo at a time; this skill gives cross-project awareness by maintaining **one registry file**
the user owns and points to — the state lives in that file, not the plugin.

## Where the registry lives (ask once, remember via the file)
The user chooses the location — a shared docs repo, a team wiki export, `~/company/PROJECTS.md`, etc.
Never assume a path or drive. If no registry is known, offer to create one and ask where. Prefer a
place the team can share (so everyone's AI reads the same source of truth).

## What it holds (safe content only)
Per project: name, repo URL/location, stack + key versions, package manager, default conventions
(branch model, ticket format, deploy target), and **knowledge-source links** (docs/wiki/design/ADR
URLs). Plus company-wide defaults (git host, CI, coding standards, the shared design system).
**Only keys, names, links, and URLs — NEVER secret values.** Env var *names* are fine (they say what a
project needs); tokens/passwords/connection-string values are forbidden here as anywhere (GIT.md).

Suggested shape (adapt to what the user has):
```markdown
# <Company> — projects registry
## Defaults
- Git host: … · CI: … · Branch model: … · Ticket format: … · Design system: <link>
## Projects
### <project-name>
- Repo: <url> · Stack: Next.js 16 + TS · pnpm · Deploy: Vercel
- Conventions: <notable ones or a link to its CLAUDE.md>
- Knowledge: docs <link> · designs <link> · runbook <link>
- Env keys (names only): DATABASE_URL, STRIPE_SECRET_KEY, NEXT_PUBLIC_API_BASE
```

## Actions
- **Register / update a project** — detect the current repo (reuse `scaffold-workspace`'s detection:
  stack, versions, pkg manager, git host, env var *names* from `.env.example`), then add/update its
  entry. Confirm the entry before writing. Never write a secret value.
- **List / query** — "what projects do we have?", "which are on Expo?", "where are the design docs for
  X?" → read the registry and answer. If a fact isn't in it, say so; offer to add it.
- **Company defaults** — record/read shared defaults so a new project starts consistent with the rest.

## How `work` uses it (proactive, on request)
When oriented in a repo, `work` can cross-reference the registry to recognize "this is project X, whose
defaults are …" and apply known conventions. **Surface it only when relevant** (don't dump the whole
registry): mention a company default when it bears on the task, offer to register a repo that isn't
listed. Act on it when asked; volunteer it when it genuinely helps.

## Notes
- **The user owns the file.** Advisory — propose entries, confirm before writing, don't restructure
  their registry. It's shareable knowledge, so keep it clean and value-only.
- **Secrets discipline is absolute here** (a registry is a tempting place to centralize config —
  don't): links and key *names* only, never a value. If asked to store a value, refuse and explain.
- Fetch/verify a linked knowledge source with `learn` when a task needs its content — the registry
  holds the *link*, `learn` pulls the *content* on demand.
