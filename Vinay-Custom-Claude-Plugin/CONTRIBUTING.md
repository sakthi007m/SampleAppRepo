# Contributing

Thanks for taking a look. This repo holds **shipkit**, a Claude Code plugin.

## How changes get in

**`master` is protected and every change needs the maintainer's approval.** Direct pushes to
`master` are blocked; changes arrive as pull requests, and a PR can only merge when:

- the maintainer has **approved** it,
- the **PR checklist is complete**,
- all review conversations are **resolved**,
- no new commits were pushed after the approval.

Steps:

1. **Create a branch** for your change: `git checkout -b fix/short-description`.
   (If you don't have write access, GitHub's **Contribute** button makes your own copy in one click —
   you don't need to set anything up manually.)
2. Make the change (see below).
3. **Open a PR** against `master` and complete the checklist in the template.
4. Wait for review. Address comments by pushing to the same branch.

**Please open an issue before starting anything large.** A PR that changes direction is more likely to
be declined than a conversation that happens first — that protects your time more than mine.

## Before you open a PR

Run the plugin's own validation — both must pass:

```bash
claude plugin validate ./plugins/shipkit --strict
claude plugin validate . --strict
```

If you changed a version, all three must match:
`plugins/shipkit/.claude-plugin/plugin.json` · `.claude-plugin/marketplace.json` · the top entry in
`plugins/shipkit/CHANGELOG.md`. A hook checks this, but check it yourself too.

## Working on skills and agents

Everything here is Markdown with YAML frontmatter — no build step.

```text
plugins/shipkit/
  ENGINEERING.md  STYLE.md  GIT.md  VERSIONING.md  RUNTIME.md   contracts loaded every session
  skills/<name>/SKILL.md                                        one skill per directory
  agents/<name>.md                                              one agent per file
  hooks/                                                        process guardrails
```

**The rules that will get a PR sent back:**

- **Never put `": "` (colon-space) inside a frontmatter `description:`.** It breaks YAML parsing and
  the file's metadata is silently dropped — the skill stops loading with no error. Use a dash instead.
- **`name:` must match the directory or filename** exactly.
- **Skills need `allowed-tools:`; agents need `tools:` and `model:`.**
- **A skill's description is loaded on every single turn**, so it's a permanent context cost. Keep it
  to the trigger words a developer would actually type — not prose explaining the skill.
- **Agents cost nothing until invoked**, so depth there is cheap. Prefer putting detail in an agent
  or below a contract's `END CORE` marker over adding to a skill description.
- **Follow the contracts.** They apply to contributions too: prove claims instead of guessing, keep
  output short and plain, never assume production is a safe target.

## Testing a change locally

The plugin is installed from a **cached copy**, not read live from disk:

```bash
/plugin marketplace add <path-to-your-clone>
/plugin install shipkit@internal-tools
```

**Restart Claude Code after editing** — the cache is only refreshed on restart, so your change won't
appear until you do.

## Commit messages

- Subject ≤ ~50 characters, imperative, with a type prefix: `feat:` `fix:` `docs:` `refactor:` `chore:`.
- Body is 1–4 bullets describing **what it enables**, not a narration of what you did.
- **No AI or co-author trailers.**
- **Never commit secrets** — no tokens, keys, or connection strings, in code or in examples.

```text
fix: stop the ports question repeating each session

- the detected ports are saved once and reused
- removes a question developers were answering twice a day
```

## Reporting a bug

Open an issue with the template. The two things that matter most: **what you expected**, and the
**exact steps to reproduce**. A skill that routed wrongly is much easier to fix if we know what you
typed.

## Security

Do **not** open a public issue for a security problem — see [SECURITY.md](SECURITY.md).

## For the maintainer

Managing who can install the plugin: [scripts/README.md](scripts/README.md).
