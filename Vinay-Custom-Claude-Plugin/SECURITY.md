# Security Policy

## Reporting a vulnerability

**Please don't open a public issue for a security problem.** A public report tells everyone about the
weakness before there's a fix.

Report it privately through **[GitHub Security Advisories](https://github.com/keerthipativinaykumar/claude-plugins/security/advisories/new)**
(Security tab → Report a vulnerability). That keeps the discussion private until a fix ships.

Please include:

- What the problem is, and what someone could do with it.
- The exact steps to reproduce it.
- Which version or commit you saw it on.

You'll get an acknowledgement within a few days. This is a personally maintained project, not a
company product with an on-call rotation — please set expectations accordingly. There is no bug
bounty.

## What's in scope

This repo is **Markdown instructions for an AI coding assistant**. It ships no runtime application
code, so the risk profile is unusual. Genuinely in scope:

- **Shell scripts in `plugins/shipkit/hooks/`** — these actually execute on a developer's machine.
  Command injection or an unsafe path here is a real vulnerability.
- **Instructions that could cause harm if followed** — anything that would lead the assistant to run
  a destructive command, target production by default, expose a secret, or weaken a security check.
- **A secret committed anywhere in the repo or its history.**
- **Prompt-injection style content** — text crafted to make the assistant ignore its safety rules.

## Not in scope

- The behaviour of Claude Code or the Claude models themselves — report those to Anthropic.
- Vulnerabilities in a user's own project that this plugin was used on.
- Advice in a skill you disagree with — that's an issue or a PR, not a security report.

## For users of this plugin

Two things worth knowing, since this plugin's whole job is to guide actions on your machine:

- **Hooks run real shell commands.** Read `plugins/shipkit/hooks/` before installing, the same way
  you'd read any script you're about to run.
- **Review what it proposes before approving it.** The contracts here are designed to keep work local
  and require confirmation before anything destructive or production-facing — but they are
  instructions to a model, not enforced sandboxing. Your approval is the real control.

## Secrets

If you find a credential committed here, report it privately as above. It will be **rotated, not just
deleted** — git history keeps anything that was ever committed.
