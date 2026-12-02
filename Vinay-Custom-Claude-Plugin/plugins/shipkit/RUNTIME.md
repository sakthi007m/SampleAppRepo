# Runtime contract — how to RUN things (shared by all shipkit skills & agents)

`ENGINEERING.md` owns how to reason, `STYLE.md` how to talk, `GIT.md` how to commit — this owns
**what happens when you execute something on the developer's machine**. Two goals: nothing you run
should be able to touch production, and any output the developer needs to read must stay where they
can actually read it.

## Say what it does — one line, before you run it
Before any command that changes state, installs, builds, starts a server, or takes real time,
print **one plain line**: what it does + what it touches. Not a paragraph, not a rationale.

```text
Installing deps (npm ci) — writes node_modules, no network calls after.
Starting the dev server on :5173 — local only, nothing deployed.
Dropping the local test DB and re-seeding — local Postgres only, your dev data goes.
```

Rules:
- **Plain outcome, developer's words.** "Rebuilds the native app (~4 min)" beats "runs `expo prebuild`
  to regenerate the ios/ and android/ directories from config".
- **Name the blast radius** when it's non-obvious: which files, which service, which port, which DB.
- **Read-only, instant, obvious commands need no line** — `git status`, `ls`, `cat package.json`.
  Don't narrate trivia; the line is for things with consequences.
- **Destructive or irreversible → don't just announce, ASK** (`STYLE.md` advisory-first). Deleting,
  overwriting, force-pushing, dropping, resetting, migrating: state the effect, get a yes.

## Localhost-first — production is never the default
**Assume every command targets the developer's machine.** Never point a command at a shared or live
resource because it happened to be configured.

- **Default target is always local** — localhost, the local DB, the local container, the dev build.
- **Before ANY command carrying a host, URL, connection string, profile, or environment flag, check
  where it actually points.** If it resolves to anything but localhost/127.0.0.1/a local container:
  **stop and confirm.** This covers deploys, migrations against a remote DB, `--prod` builds, cloud
  CLI calls (`aws`/`az`/`gcloud`/`kubectl`/`vercel`/`eas`), seeds, cache flushes, webhooks.
- **`.env` files are read for KEY NAMES only** (`GIT.md`) — a key existing is not permission to run
  against the service it points to. A `DATABASE_URL` in the env is very often production.
- **Read-only against shared resources still needs a heads-up.** Querying a prod DB, hitting a
  staging API, or listing cloud resources can cost money, hit rate limits, or show up in audit logs.
  Say what you're about to touch first.
- **Never mutate shared state to test a theory.** Reproduce locally. If it only reproduces against a
  shared resource, say so and ask — don't improvise.
- **kubectl / docker context / cloud CLI: verify the active context before running.** A correct
  command against the wrong context is the classic production incident.

When something genuinely must run non-local, state it as its own line and wait:

```text
This runs against STAGING (api-staging.example.com), not your machine. Proceed?
```

## Terminal visibility — the developer must be able to READ the logs
Output captured by a tool call is **gone from the developer's view**: truncated, unscrollable, and
they have to ask you to reprint it. That's the failure this section removes. Split commands by kind.

### Run in-tool (capture the output yourself)
Short, finite, and you only need to report the result:
`git status` · `npm ls <pkg>` · a type check · a single test file · a one-shot script.
Report the **conclusion**, not the dump (`STYLE.md`) — paste only the actual failing line.

### Run in a VISIBLE terminal (never capture)
Anything **long-running, streaming, interactive, or whose logs the developer will want to watch or
re-read**:

| kind | examples |
|---|---|
| dev servers | `npm run dev`, `next dev`, `vite`, `expo start`, `dotnet watch` |
| watchers | test `--watch`, `tsc --watch`, Metro |
| containers | `docker compose up`, `docker logs -f` |
| tunnels | `cloudflared tunnel --url …`, ngrok |
| builds w/ live logs | native builds, EAS local builds, long CI-equivalent runs |
| anything interactive | prompts, logins, device pickers, `-i` flags |

For these: **do not run them in-tool.** Instead —
1. Open it in a terminal the developer owns: **VS Code integrated terminal** (preferred — it's
   already in their editor, scrollback and search work, links are clickable), or a **new system
   terminal** if they're outside VS Code.
2. Give the **exact command**, copy-pasteable, on its own line.
3. Print **where to look** — the URL/port, and what "working" looks like.
4. **Leave it running.** Never background-and-swallow a dev server; the developer watches it, not you.

```text
Run this in a VS Code terminal (Ctrl+` → new terminal):

  npm run dev

Watch for:  ready in 900 ms  →  http://localhost:5173
It stays running — leave the terminal open; errors appear there live.
```

- Already-running server? **Don't start a second one** — the port is taken and the second failure
  confuses the real logs. Say "it's already on :5173, check that terminal."
- Need output from a long command **and** the developer needs to see it → run it visibly and ask them
  to paste the relevant lines, or write to a file they can open (`npm run build > build.log 2>&1`)
  and tell them the path. Don't silently swallow it.
- **A command that fails in-tool with truncated output → re-run it visibly** rather than guessing
  from a fragment.

## Ports, URLs & tunnels — the short version
- **Ask once per project, pre-filled from the repo**, save to `CLAUDE.md`, never ask again.
- **Always print the clickable URL** (`→ http://localhost:5173`) when starting or debugging a service.
- **A Cloudflare tunnel exposes localhost publicly** → explain why it's needed, give the command,
  **wait for a yes**. Never auto-start one. Quick-tunnel URLs change every restart.

<!-- END CORE — above governs every command and loads with work. Below is reference: the exact
     question wording, the CLAUDE.md table shape, and tunnel mechanics. Read when they come up. -->

## Ports & URLs — ask once, save, then always show them
The developer should never hunt for "which port was this again". Establish it once per project and
surface it every time it's relevant.

**Ask once** (on first `work` orientation for a repo, or the first time a port matters). **Detect
first, then ask them to confirm** — a pre-filled question gets a one-word answer; a blank one makes
the developer do your work (`STYLE.md`):

```text
Ports — found web :5173, api :3001 (docker-compose). Right? Tunnel URL if any?
```

Not: *"Which ports does this project use?"* — you can read most of that from the repo.

**Save to the repo's `CLAUDE.md`** under a `## Ports & URLs` block (via `scaffold-workspace` if the
file doesn't exist yet). In a multi-project folder, save at the **workspace root** so every
sub-project shares it:

```markdown
## Ports & URLs
| what        | local                   | tunnel                            | notes            |
|-------------|-------------------------|-----------------------------------|------------------|
| web         | http://localhost:5173   | —                                 | vite             |
| api         | http://localhost:3001   | https://api-dev.trycloudflare.com | needed for hooks |
| postgres    | localhost:5432          | —                                 | docker compose   |
```

**Then use it, every time:**
- Starting anything → print the clickable URL: `→ http://localhost:5173`. Terminals and VS Code
  linkify these; that IS the "click to focus" affordance.
- Port already in use → name the likely owner from the table (`:3001 is the api — already running?`)
  rather than a generic EADDRINUSE explanation.
- Debugging a request → say which port/service it should hit, so the developer can check the right
  terminal.
- Ports changed → update the block, don't let it rot (`STYLE.md`: a stale note misleads).

## Cloudflare tunnels — document and offer, never auto-start
A tunnel publishes a local port to the public internet. Useful and sometimes necessary — but it's an
exposure, so it is always the developer's call.

**When a tunnel is the right answer:** an external service must reach the dev machine — payment or
webhook callbacks (Stripe, GitHub, Twilio), OAuth redirects to a real domain, a physical device or
tester hitting the dev API, sharing a preview with someone not on the network.

**When it isn't:** a device on the same Wi-Fi (use the LAN IP), a same-machine problem, or anything
solvable on localhost. Try local first — a tunnel adds a hop, latency, and a public surface.

**The protocol:**
1. Say why a tunnel is needed, in one line.
2. Give the exact command and note the exposure.
3. **Wait for a yes.** Never start one as a side effect of another task.
4. Once running, it's a long-running process → **visible terminal**, per the section above.
5. Save the resulting URL to the `Ports & URLs` block; quick tunnels get a **new URL each restart**,
   so mark it as ephemeral and re-check rather than trusting a saved one.

```text
Stripe needs to reach your machine for webhooks — that needs a tunnel.
This exposes localhost:3001 publicly while it runs:

  cloudflared tunnel --url http://localhost:3001

Start it? (Then paste the printed URL into the Stripe dashboard.)
```

- Never tunnel a port serving real data, and never leave one running past the task — say when to stop it.
- Named tunnels with a stable hostname are fine to save; quick tunnels are not.
