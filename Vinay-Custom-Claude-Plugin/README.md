# claude-plugins

A Claude Code plugin marketplace (`internal-tools`).

One plugin lives here: **[shipkit](plugins/shipkit/)** — a full-stack engineering toolkit for
Claude Code. 50 skills, 13 agents, 5 process hooks.

## Install

```bash
# in Claude Code
/plugin marketplace add C:\GTS\claude-plugins
/plugin install shipkit@internal-tools
```

Installing from a local path means edits are live immediately — no reinstall after a change.
Teammates can add the same path, or clone this repo and point at their copy.

## Use it

One command. Everything else is routed for you:

```bash
/shipkit:work
```

Then say what you need in plain English — *"fix this bug"*, *"review my branch"*, *"deploy this"*,
*"make it multi-tenant"*. It detects your project, then picks the right specialist. You never type a
skill name.

## What shipkit does

| | |
|---|---|
| **Build** | Plan → implement → review → test, with a gate between each phase |
| **Fix** | Root-cause debugging across UI, API, and database — including sibling repos |
| **Ship** | Quality gates that run your real build and tests, release strategy, rollback plans |
| **Stacks** | React · Next.js · React Native · Expo · Node · .NET · Python — version-detected, not assumed |
| **Depth** | Backend, database, infra, Kubernetes, security, SecOps, SaaS multi-tenancy, enterprise readiness |
| **Review** | Severity-ranked findings with a file:line and a failure scenario for each |

Full catalogue: **[plugins/shipkit/README.md](plugins/shipkit/README.md)**

## How it behaves

Five shared contracts load every session and govern every skill:

- **`ENGINEERING.md`** — reason from first principles, fix root causes, **prove claims instead of
  guessing**, verify your own work before saying it's done.
- **`STYLE.md`** — short, plain English. Terse but never lossy: cut words, never facts.
- **`RUNTIME.md`** — **localhost-first, production never by default.** Long-running commands open in
  a terminal you can actually read.
- **`GIT.md`** — no AI trailers, never commit secrets, commit messages framed by what they enable.
- **`VERSIONING.md`** — detect the installed version before giving version-specific advice.

## Repo layout

```text
.claude-plugin/marketplace.json   marketplace manifest
plugins/shipkit/                 the plugin — skills, agents, hooks, contracts
investigations/                   work log: what changed, why, how it was verified
```

## Contributing

`master` is protected — changes come in as pull requests and need the maintainer's approval.
Start with [CONTRIBUTING.md](CONTRIBUTING.md); please open an issue before anything large.

- [Contributing guide](CONTRIBUTING.md) · [Code of Conduct](CODE_OF_CONDUCT.md) · [Security policy](SECURITY.md)
- Version and changelog: [plugins/shipkit/CHANGELOG.md](plugins/shipkit/CHANGELOG.md)
- Licensed under the [MIT License](LICENSE).

Built as a personal project and maintained in spare time — issues and PRs are welcome, but response
times will vary.
