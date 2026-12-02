---
name: infra
description: Run software somewhere reliably — cloud (AWS/Azure/GCP) and self-hosted, local dev environments, networking (DNS, TLS, ports, proxies, firewalls, CORS at the edge), availability and failover, deploys and rollback, environments and configuration, secrets handling, monitoring, and cross-OS work on Linux, Windows, and macOS. Carries the durable method and fetches provider and tool specifics via learn. Use for "deploy this", "it works locally but not in prod", "set up staging", "we need HTTPS", "why is this unreachable", "make it highly available", "this only breaks on Windows". Detects the existing infrastructure and the host OS first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Infra (run it somewhere, reliably)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, root-cause, **mitigate before
forensics** during an incident) and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English, signal
confidence). This skill carries the **durable method** — environments, networking, availability,
deploys, and OS differences. For **provider and tool specifics** (an AWS service's current limits, a
Terraform resource's arguments, today's Azure pricing), route to `learn` — never assert them from
memory; these change constantly. **Method here; current facts via `learn`.**

**`${CLAUDE_PLUGIN_ROOT}/RUNTIME.md` is non-negotiable in this skill** — it's the one that can reach
production. Every `aws`/`az`/`gcloud`/`kubectl`/`vercel`/deploy command: **verify what it targets
before running it** (active context, profile, subscription, cluster, environment flag) and state the
target in one line. Anything non-local **waits for an explicit yes** — including read-only calls,
which still cost money and appear in audit logs. Reproduce locally first whenever the problem allows.

Pairs with `docker`
(containerizing the app), `kubernetes` (orchestrating it), `secops` (pipeline hardening, monitoring,
on-call), `security` (the controls), `ci-cd` (the pipeline that deploys), and `architecture` (what to run).

## Step 0 — Detect what exists and where you are
Never advise blind, and never assume the OS. Detect, then state it in one line.

**The infrastructure:**

| Signal | Where |
|---|---|
| Containers | `Dockerfile`, `docker-compose.yml`, `.dockerignore` → `docker` |
| Orchestration | `k8s/`, `*.yaml` with `kind:`, `helm/`, `Chart.yaml` |
| IaC | `*.tf` (Terraform), `*.bicep`, `template.yaml` (SAM), `serverless.yml`, `pulumi.*`, `cdk.json` |
| Platform config | `vercel.json`, `netlify.toml`, `fly.toml`, `render.yaml`, `app.yaml`, `Procfile`, `azure-pipelines.yml` |
| CI/CD | `.github/workflows/`, `.gitlab-ci.yml`, `azure-pipelines.yml` → `ci-cd` |
| Config surface | `.env.example` — read the **key names only**, never values (`GIT.md`) |
| Web/proxy | `nginx.conf`, `Caddyfile`, `traefik.*`, an ingress manifest |

**The host OS** — commands, paths, and line endings differ. Confirm before handing over a command:
`uname -s` (Linux/Darwin) · Windows shows in the environment. Don't hand a `systemctl` command to a
macOS user or a `chmod` fix to a Windows one.

**Read-only by default.** Inspecting config, reading logs, and describing resources is fine.
**Anything that changes infrastructure — deploy, scale, restart, `terraform apply`, DNS edits,
firewall rules, deleting anything — needs explicit approval with the exact command shown first.**
Production changes especially. State the blast radius before asking.

## Environments — parity is the whole point
"Works on my machine" is a parity failure. The closer dev/staging/prod are, the fewer surprises.

- **Same artifact through every environment.** Build once, promote the *same* image/bundle; don't
  rebuild per environment. A rebuilt artifact is a different artifact.
- **Config comes from the environment, code does not change.** Twelve-factor: config in env vars or a
  secret manager, keyed per environment. If a code branch decides "am I in prod?", that logic is a bug
  waiting for staging to lie to you.
- **Keep an `.env.example` with every key name** (no values) so a new machine can be set up — this is
  what `get-it-running` reads.
- **Staging should mirror prod's shape** (same DB engine + version, same proxy, same auth) even if
  smaller. A staging on SQLite proves nothing about a Postgres prod.
- **Seed/anonymized data** in non-prod. Never copy real personal data down into dev — that's a breach,
  not a convenience (`compliance`).

## Networking — where most "it's unreachable" bugs actually live
Diagnose in layers, outside-in. Don't guess; each layer has a cheap test.

1. **DNS** — does the name resolve, to the right address? (`dig`/`nslookup`/`Resolve-DnsName`.)
   Remember **TTL and propagation** — a just-changed record is still cached somewhere.
2. **Reachability** — is the host reachable, is the **port** open? Blocked ports are usually a
   **security group / firewall / NSG** rule, not the app. Check the cloud firewall *and* the host one
   (`ufw`, `firewalld`, Windows Defender Firewall).
3. **TLS** — is the certificate valid, unexpired, for the **right name**, with the **full chain**?
   A missing intermediate works in a browser and fails in curl/mobile — a classic. Automate renewal
   (ACME/Let's Encrypt or the provider's manager); an expired cert is a self-inflicted outage.
4. **Proxy/ingress** — is the reverse proxy routing to the right upstream, with sane timeouts and
   body-size limits? Proxy defaults cause "works direct, fails through the LB" (`413`, `504`).
   Forwarded headers (`X-Forwarded-For`/`Proto`) must be set, or the app builds wrong URLs and logs
   the proxy's IP for everyone.
5. **The app** — is it listening on the expected interface? **Binding to `127.0.0.1` inside a
   container or VM makes it unreachable from outside** — bind `0.0.0.0`. Extremely common.
6. **CORS** — a browser-only failure with a clear console message. Fix at the app or edge, and never
   by reflecting `*` with credentials. Server-to-server calls are unaffected (`backend`).

**Localhost, containers, and networks:** `localhost` inside a container is the *container*, not the
host. Use the service name on a compose network, or the host gateway alias (`docker`). Port
*published* vs *exposed* is a real distinction.

## Availability — decide the target before buying the complexity
Ask **what downtime actually costs** before designing for five nines. Most products need "recovers
quickly", not "never fails".

- **Name the SPOFs** — a single instance, a single DB, a single AZ, one DNS provider, one CI account.
  You don't have to remove them all; you have to *know* them.
- **Redundancy ladder** (climb as the cost of downtime justifies): one instance → multiple instances
  behind a load balancer with health checks → multi-AZ → multi-region (expensive; needs a data story).
- **Statelessness is the prerequisite** for horizontal scale. Session in memory, files on local disk,
  and in-process caches all break the moment there are two instances — move them to shared storage.
- **Health checks: liveness ≠ readiness.** Liveness failing → restart me. Readiness failing → stop
  sending traffic. Wiring a deep dependency check into liveness causes restart loops during a
  downstream blip.
- **Define RTO and RPO** (how fast back, how much data lost) — they dictate the backup and failover
  design, not the other way round. **Test the restore and the failover**; untested DR is fiction.
- **Graceful shutdown** — drain connections on SIGTERM, or every deploy drops in-flight requests.

## Deploys & rollback — the change most likely to break prod
- **Every deploy needs a rollback path you've actually used.** "Roll forward" is a plan only when
  forward is fast and safe.
- **Strategies:** rolling (default, simple) · blue-green (instant switch and rollback, double
  resources) · canary (small % first, needs metrics to judge). Pick by risk and cost.
- **Decouple schema from code** — expand/migrate/contract, so a rollback of the app doesn't hit a
  schema it can't read (`database`).
- **Feature flags** separate *deploy* from *release* — ship dark, enable gradually, kill instantly.
  The fastest mitigation in an incident is usually a flag, not a redeploy.
- **Automate it in CI/CD** (`ci-cd`) so deploys are repeatable and logged. A manual deploy from a
  laptop is unauditable and unrepeatable.
- **After deploy, watch** error rate and latency for a defined window before calling it done.

## Configuration & secrets
- **Config in the environment; secrets in a secret manager** (cloud KMS/Secrets Manager, Key Vault,
  Vault, or the platform's encrypted variables) — never in the repo, never in an image layer, never in
  a log line, never in a client bundle.
- **Anything reaching the browser or a mobile binary is public.** A `NEXT_PUBLIC_*`/`EXPO_PUBLIC_*` or
  bundled key can be extracted — only publishable keys go there (`integrations`).
- **Rotate on exposure, and rotate on a schedule.** A leaked secret is leaked permanently; rotation is
  the only fix. If a secret ever hit a commit, treat it as compromised even after removal — history
  keeps it.
- **Least privilege** on every credential; prefer short-lived identity (OIDC from CI, instance roles)
  over long-lived static keys.
- **You may read and document key *names*; never read out, log, or write a value** (`GIT.md`).

## Monitoring — know before your users tell you
- **The four you almost always need:** error rate, latency (p95/p99, not the mean), traffic, and
  saturation (CPU, memory, disk, connections, queue depth).
- **Centralize logs** off the machine — a log on a dead instance is gone. Structured, with a
  correlation id (`backend`).
- **Alert on user-visible symptoms**, page rarely, and make every alert actionable. Alert fatigue
  means real ones get ignored.
- **Watch the boring killers:** disk filling, certificates expiring, backup jobs failing silently,
  cloud quota limits. These cause more outages than clever bugs.
- **Uptime checks from outside** your network — internal checks pass during a DNS or edge failure.

## Cross-OS — Linux, Windows, macOS
Development and production frequently differ; a bug that only appears on one OS is usually one of these.

| Concern | Linux | macOS | Windows |
|---|---|---|---|
| Paths | `/` separator, **case-sensitive** | `/`, case-**insensitive** by default | `\` (and `/` mostly works), case-insensitive, ~260-char path limit unless long paths enabled |
| Line endings | LF | LF | CRLF — set `.gitattributes` (`* text=auto`) or scripts and diffs break |
| Shell | bash/sh | zsh/bash | PowerShell / cmd; Git Bash for POSIX. Command syntax differs — don't hand over the wrong one |
| Services | `systemd` (`systemctl`, `journalctl`) | `launchd` (`launchctl`), Homebrew services | Windows Services (`Get-Service`), Event Viewer |
| Permissions | POSIX modes, `chmod` | POSIX + Gatekeeper/quarantine | ACLs (`icacls`); no `chmod`. The **executable bit doesn't survive** a Windows checkout |
| Ports/processes | `ss -tlnp`, `lsof -i` | `lsof -i` | `Get-NetTCPConnection`, `netstat -ano` |
| Env vars | `export X=1`, `$X` | same | `$env:X = '1'`; no inline `VAR=x cmd` prefix |
| Containers | native | VM-backed (slower bind mounts) | VM/WSL2-backed (slow cross-filesystem mounts — keep the repo *inside* WSL) |
| CPU arch | often x86_64 | **arm64** on Apple Silicon | x86_64 / arm64 |

**The recurring cross-OS bugs, in order of frequency:**
1. **Case-sensitivity** — `import './Button'` for a file named `button.tsx` works on macOS/Windows and
   **breaks the Linux CI build**. The single most common "only fails in CI" cause.
2. **CRLF vs LF** — a shell script with CRLF fails in a Linux container with a confusing
   `bad interpreter` error. Fix with `.gitattributes`.
3. **Architecture mismatch** — an image or native module built for arm64 (Apple Silicon) failing on an
   x86_64 server, or vice versa. Build multi-arch or match the target.
4. **Path assumptions** — hardcoded `/` or `\`, or a hardcoded `/tmp`. Use the language's path API.
5. **Missing native build tools** — node-gyp/Python builds needing Xcode CLT, build-essential, or MSVC
   Build Tools. Usually surfaces during install → `get-it-running`.
6. **Docker filesystem performance** on macOS/Windows bind mounts — a "slow install" that's really I/O.

**Containerize to erase most of this** (`docker`) — then dev and prod share one Linux userspace and
the OS differences stop mattering for the app, though not for the developer's tooling.

## Incidents — mitigate first
Per `ENGINEERING.md`: **Mitigate → Restore → Investigate → Prevent.** During an outage, ask "what
changed, what's impacted, how do we restore?" — not "who did this?". Roll back, kill the flag, or fail
over *first*; root-cause with the pressure off. Then a blameless postmortem in `investigations/`.
The fastest mitigations, in order: feature flag off · rollback to the last good artifact · scale up ·
fail over · disable the failing dependency.

## Guardrails
- **Detect existing infra and the host OS first.** Never hand over a command for the wrong OS or
  invent resources that don't match their platform.
- **Never assert a provider limit, price, quota, or API from memory** → `learn`, cite source + date,
  mark unverified `Needs-validation`. Cloud facts go stale fastest of anything in this plugin.
- **Read-only by default.** Any change to running infrastructure needs explicit approval, with the
  exact command and its blast radius stated first. Never run a destructive command speculatively.
- **Never output a secret value**; key names only (`GIT.md`).
- **Right-size** — say plainly when Kubernetes, multi-region, or a service mesh isn't warranted. A
  managed platform is the correct answer far more often than a cluster (`architecture`).
- **Test the restore, the rollback, and the failover** — or say clearly that they're unverified.
- Non-trivial infra work and every incident → an `investigations/` entry (`STYLE.md`); a consequential
  platform choice → an ADR via `architecture`.
