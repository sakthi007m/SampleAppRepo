---
name: compliance
description: Build and review software for regulated/high-stakes domains — healthcare, finance, and any app needing audit trails, certifications, or data-residency guarantees. Carries the durable METHOD (audit logging, reconciliation, data-residency, access control, retention, evidence for certification) and fetches the CURRENT specific regulation/standard via learn (rules change and are jurisdiction-specific). Use for "HIPAA/GDPR/SOC2", "audit log", "reconciliation", "data residency", "is this compliant", "certification". Advisory — flags risk, never certifies.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Compliance (regulated-domain method — audit, residency, certification)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. This skill carries
the **engineering method** for compliance-sensitive software — the patterns that recur across
regulations. The **exact rule (HIPAA safeguard, GDPR article, SOC 2 control, PCI requirement, a
region's data-residency law) is specific, changes, and is jurisdiction-dependent — fetch it via
`learn`/official sources, never state it from memory.** Method here; the binding text via `learn`.

> **You advise; you do not certify.** Nothing here makes an app "HIPAA-compliant" — that's a legal/
> auditor determination. Frame output as *"here's the engineering gap / what a control requires"*,
> and say plainly when something needs a compliance officer or lawyer, not an engineer.

## Step 0 — Which regime, which data, which jurisdiction?
Pin it before advising (ask if unstated): **What regulation/standard** (HIPAA, GDPR, CCPA, SOC 2, PCI
DSS, ISO 27001, HITRUST, region-specific)? **What sensitive data** (PHI, PII, payment, biometric)?
**Which jurisdictions/regions** (EU, US, India DPDP, etc. — drives residency)? The answer changes
everything downstream. Then fetch that regime's current requirements via `learn`.

## The durable compliance method (recurs across regimes)
- **Data classification first.** Know exactly what sensitive data exists, where it flows, where it
  rests. You can't protect or audit what you haven't mapped. Tag PHI/PII/payment fields explicitly.
- **Audit logging — tamper-evident, complete, queryable.** Log *who did what to which record, when,
  from where, and the outcome* — for every access/change to sensitive data (not just writes; reads of
  PHI are often auditable). Append-only / immutable store; time-synced; retained per the regime's
  period. **Never log the sensitive values themselves** into the audit trail (log the *event*, not the
  SSN). This is the #1 thing auditors check — make it real, not a `console.log`.
- **Access control — least privilege + provable.** Role/attribute-based; every access decision
  enforced server-side (never client-only); access grants/revocations themselves audited. Be able to
  answer "who can see this patient's record?" with evidence.
- **Data residency & sovereignty.** Sensitive data may be legally required to stay in-region (EU data
  in EU, health data in-country). Pick vendor regions accordingly (ties to `integrations` — Firebase/
  Supabase/Sentry/Datadog are region-pinned) and prevent cross-region leakage (backups, logs, and
  analytics count as data movement too).
- **Encryption in transit & at rest** — TLS everywhere; encrypted storage; key management; and for
  health/payment, often field-level encryption for the most sensitive columns.
- **Retention & deletion.** Enforce the required retention period *and* honest deletion (GDPR
  right-to-erasure, but health records often have a mandated *minimum* retention — these can conflict;
  surface it). Automate, don't rely on manual purges.
- **Reconciliation.** For financial/transactional/health-record integrity: a routine that verifies two
  sources of truth agree (ledger vs bank, app state vs system-of-record, event count vs stored rows),
  flags drift, and produces an auditable report. Design it to *detect* silent divergence — that's its
  whole purpose. Idempotency keys + reconciliation catch double-charges/lost writes.
- **Consent & data-subject rights.** Capture, timestamp, and honor consent; support access/export/
  delete requests within the regime's SLA.
- **Evidence for certification.** Certifications (SOC 2, HITRUST, ISO) are won with *evidence over
  time* — the logs, policies, access reviews, and change records must exist and be exportable. Build
  the system so producing evidence is a query, not a scramble.
- **Change control & traceability.** Reviewable, traced changes to systems handling regulated data
  (ties to `GIT.md` clean history + PR trail; `git-github` for protected branches/CODEOWNERS).

## Applying it (per request)
1. **Frame** the regime + data + jurisdiction (Step 0). Fetch the current specific requirements via `learn`.
2. **Gap-check** the codebase against the method above — grep for where sensitive data is handled,
   whether audit logging exists, where access is enforced, where data rests. Cite `file:line`.
3. **Report gaps by severity** (symptom → requirement it violates → fix), separating *engineering*
   gaps (you can fix) from *policy/legal* gaps (needs a compliance officer). Never claim compliance.
4. **Log** the review in `investigations/` (method, gaps, what was verified) — itself part of an audit trail.

## Guardrails
- **Never assert a regulation's current text from memory** — fetch it (`learn`), cite source + date,
  mark anything unconfirmed `Needs-validation`. Regs differ by version *and* jurisdiction.
- **Never certify or say "this is compliant."** Advise on engineering gaps; defer the determination
  to auditors/legal. Say so explicitly.
- **Never weaken a control to ship faster** without flagging it loudly as a compliance risk + who must sign off.
- **Sensitive values never in logs, audit trails, chat, or commits** (`GIT.md`). Log the event, not the data.
- For the *system design* of a regulated app (isolation, residency architecture) pair with `architecture`.
