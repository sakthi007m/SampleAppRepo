---
name: secops
description: Security and reliability in the pipeline and in production — scanning that blocks builds (SAST, dependency, secrets, container, IaC), SBOM and provenance, hardening CI/CD itself, runtime secrets delivery, least-privilege access, security monitoring, alerting people trust, on-call, incident response, postmortems, and anomaly detection / AIOps without outsourcing judgment. Use for "add security scanning to CI", "we're drowning in alerts", "set up on-call", "why did nobody notice", "SBOM", "harden our pipeline", DevSecOps. Detects the existing CI and monitoring stack first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# SecOps & DevOps practice (pipeline, production, and the humans on call)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (mitigate before forensics; verify your own work),
`${CLAUDE_PLUGIN_ROOT}/STYLE.md`, and `${CLAUDE_PLUGIN_ROOT}/RUNTIME.md` (pipeline and cloud commands
target real infrastructure — **verify what they point at before running**). This skill carries the
**durable method**. For **tool specifics** (a scanner's current flags, an action's version, a
provider's alerting API), route to `learn`. **Method here; current facts via `learn`.**

Pairs with `security` (the controls being enforced), `ci-cd` (pipeline mechanics), `infra` (what runs
where), `kubernetes` (orchestration), `checklists` (the release gates), and `compliance` (evidence
auditors want).

## Step 0 — Detect what exists before proposing anything
CI system and workflows · existing scanners · where secrets come from · monitoring/APM in use ·
alert destinations · whether an on-call rotation exists. **Adding a second overlapping tool is a
common, expensive mistake** — extend what's there unless it genuinely can't do the job.

## Shift left — but only with signal
Catching problems early is cheap. Catching them with a **noisy tool nobody trusts is worse than not
catching them**, because the team learns to click past failures.

**The rule: a check that blocks the build must be trustworthy enough that a failure is always worth
stopping for.** Everything else reports without blocking, until its false-positive rate earns promotion.

| Layer | Catches | Block the build? |
|---|---|---|
| **Secret scanning** | committed credentials | **Yes** — near-zero false positives, and the damage is immediate |
| **Dependency scan** | known-vulnerable packages | Yes for critical/high **with a reachable path**; report the rest |
| **SAST** | injection, unsafe APIs, bad crypto | Start reporting-only; block on high-confidence rules once tuned |
| **Container scan** | vulnerable base image + OS packages | Yes on critical, and rebuild on a fresh base regularly |
| **IaC scan** | public buckets, open security groups, missing encryption | **Yes** — these are direct exposure |
| **License check** | incompatible licenses | Depends on the business; ask |

- **Fail fast, fail cheap** — the cheapest checks first so feedback is quick (`ci-cd`).
- **A permanently-failing or permanently-ignored check must be fixed or removed.** Broken windows in CI
  train the team to ignore red.
- **Suppressions need a reason and an expiry**, in the file, reviewed like code. Unbounded suppression
  lists are how scanning quietly dies.

## Hardening the pipeline itself — it's a production system
CI has credentials to everything. It is a top-tier target and often the softest one.

- **No long-lived cloud keys in CI.** Use short-lived, workload-identity federation (OIDC) so there's no
  static secret to steal (`ci-cd` for the wiring; fetch current setup via `learn`).
- **Least privilege per workflow** — a test job does not need deploy rights. Scope tokens per job.
- **Pin third-party actions/images by digest, not a floating tag** — a tag can be moved under you.
  This is a real, exercised supply-chain path.
- **Untrusted input must not reach a privileged job.** PRs from forks get no secrets; never interpolate
  a PR title or branch name into a shell command (script injection).
- **Protect the release path** — required reviews, protected branches, and no direct pushes to what
  deploys (`git-github`). If a single compromised account can ship to production, nothing else matters.
- **Build logs are output too** — masked secrets still leak through base64, error dumps, and `set -x`.

## SBOM & provenance
- An **SBOM** lists what's actually in a build. Its value is answering *"are we affected?"* in minutes
  when the next widely-exploited dependency vulnerability lands — instead of days of guessing.
- **Generate it in CI, store it with the artifact**, and keep it for as long as the artifact can be
  deployed or rolled back to.
- **Signing and provenance** (who built this, from which commit, on which runner) matters most where
  artifacts cross trust boundaries or are customer-distributed.
- Enterprise and regulated buyers increasingly require both (`enterprise`, `compliance`).

## Secrets in delivery — how they reach the running process
- **A secret manager or the platform's secret store**, injected at runtime — not baked into an image,
  not in the repo, not in a build arg (build args persist in image layers).
- **Rotation must be routine and non-disruptive**; if rotating requires downtime it won't happen when
  it urgently should (`security`).
- **Different secrets per environment**, always. A shared credential means a staging compromise is a
  production compromise.
- **Detect, then rotate.** A secret found in history is compromised regardless of whether the commit
  was removed (`GIT.md`, `security`).

## Access — least privilege, and actually reviewed
- **Humans get time-bound, role-based access**; standing production admin for everyone is the norm
  that audits fail on.
- **Break-glass access exists, is logged immutably, and triggers a review** — not a shared password in
  a wiki.
- **Access reviews on a schedule** — the leaver who kept access is a standard finding (`enterprise`).
- **Service accounts are scoped per service**, never shared, never personal accounts.

## Monitoring for security, not just uptime
Uptime monitoring answers "is it up?"; security monitoring answers "is something wrong?".
- **Log the security-relevant events centrally**: auth successes and failures, permission denials,
  privilege changes, admin/support access, data export, config changes (`enterprise` for the audit log).
- **Alert on patterns, not single events** — a spike in 401s, a login from a new country immediately
  after a password reset, one account enumerating ids sequentially (that's IDOR probing).
- **Logs must survive the incident** — ship them off-host; an attacker with host access edits local logs.
- **Never log secrets or full sensitive payloads** (`GIT.md`) — log the fact and the identifiers.

## Alerting that people trust
The failure mode is not too few alerts; it's **too many, so real ones are missed**.
- **Every alert must be actionable and have an owner.** If the response is "yeah, that happens", it's a
  dashboard metric, not an alert.
- **Alert on symptoms users feel** (error rate, latency, failed logins) rather than causes (CPU) —
  cause-alerts fire when nothing is wrong and stay quiet when something is.
- **Page only for what needs a human now.** Everything else is a ticket or a digest. Pager fatigue is a
  reliability risk in itself.
- **Track alert precision.** A rule that's mostly false positives is actively harmful — fix or delete it.
- **Every alert links to a runbook** — an alert at 3am with no next step wastes the responder's best hour.

## On-call & incident response
- **A rotation with clear ownership and a real escalation path**, not "whoever notices".
- **Declare incidents early and cheaply.** A false alarm costs a Slack channel; a delayed declaration
  costs the outage.
- **Roles during an incident**: someone commands, someone communicates, someone investigates. One person
  doing all three does none well.
- **Mitigate → restore → investigate → prevent** (`ENGINEERING.md`). Roll back first; understand later.
- **Communicate on a schedule** even when there's nothing new — silence is read as "nobody's on it"
  (`enterprise` for the status page commitment).
- **Blameless postmortems in `investigations/`** with systemic actions that have owners and dates.
  A postmortem generating no change is theatre. Recurring issues → `retro`.

## AIOps & anomaly detection — useful, with a hard boundary
Automated anomaly detection genuinely helps at scale: correlating alerts, spotting an unusual pattern
in noise, surfacing the deploy that changed a metric, summarizing a long incident timeline.

**The boundary: it proposes, humans decide anything consequential.** Specifically —
- **Never let automation take a destructive or production-changing action unattended** (rollback,
  scaling to zero, blocking traffic, deleting resources) without a human in the loop. A false positive
  then becomes a self-inflicted outage.
- **A model's confidence is not evidence.** Verify against the actual signals before acting
  (`ENGINEERING.md`: facts before theories).
- **Don't feed secrets, customer data, or full logs into an external service** without checking the
  data-handling terms and residency obligations (`compliance`, `enterprise`).
- **Anomaly detection needs a baseline** — it is near-useless on a system without consistent
  instrumentation. Fix the telemetry first; the tooling can't compensate for missing signal.
- Good starting uses: alert grouping, noise reduction, first-draft incident timelines, spotting the
  correlated deploy. Poor uses: unattended remediation, replacing a runbook, or as the sole basis for
  a root-cause claim.

## Guardrails
- **Detect the existing CI/monitoring stack first**; extend rather than adding an overlapping tool.
- **Pipeline and cloud commands target real infrastructure** — verify the context/target before running,
  and get an explicit yes for anything non-local (`RUNTIME.md`).
- **Never assert a scanner's current flags, an action's version, or a provider's API from memory** →
  `learn`, cite source + date.
- **Never output a secret value**, including from a scanner's findings — report name and location, and
  say it must be rotated (`GIT.md`, `security`).
- **A blocking check must be trustworthy**; introduce new scanners in report-only mode first.
- **Automation never takes an unattended destructive production action** — propose, don't execute.
- **A live security incident escalates to a human** (`security`); don't quietly remediate customer-data
  exposure.
