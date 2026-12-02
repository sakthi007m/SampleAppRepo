---
name: enterprise
description: Make a product sellable to large organizations — SSO (SAML/OIDC), SCIM provisioning, granular RBAC, immutable audit logs, data residency and regional deployment, retention and legal hold, security questionnaires and vendor reviews, SLAs and status pages, support tiers, penetration-test readiness. Use for "we need SSO", "they're asking for SCIM", "fill this security questionnaire", "add an audit log", "they want EU data residency", "what's blocking this enterprise deal". Advisory — flags gaps, never certifies.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Enterprise readiness (selling to large organizations)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. This skill carries
the **durable method** — what large buyers require and how to build it. For **current specifics** (a
standard's present control set, an identity provider's setup, a framework's SAML library), route to
`learn` — these change and are vendor-specific. **Method here; current facts via `learn`.**

Pairs with `saas` (the multi-tenant base this builds on), `compliance` (regulated domains and
certification), `security` (the controls themselves), `infra` (regional deployment), and
`architecture` (the ADRs these decisions demand).

**Advisory only.** This flags gaps and builds capability. It does **not** certify compliance, and
saying "we're SOC 2 ready" is a claim only an auditor can make (`compliance`).

## Why this exists — the deal blocks, not the features
Enterprise deals stall on a predictable list. None are product features; all are prerequisites. The
pattern: **the buyer's security and IT teams have veto power, and they ask the same questions every
time.** Build for that list and deals stop stalling.

Rough order of how often they block:
1. **SSO** — "our users don't get separate passwords." Often non-negotiable.
2. **Security questionnaire / vendor review** — a spreadsheet that gates procurement.
3. **Audit logs** — "who did what, when."
4. **RBAC** — "our admins shouldn't see everything."
5. **SCIM / provisioning** — at a few hundred seats, manual user management stops scaling.
6. **Data residency** — jurisdiction-specific; a hard blocker where it applies.
7. **SLA, support tiers, status page** — contractual, not technical, but engineering must back them.

**Say plainly which of these a deal actually needs.** Building all seven speculatively is a large
cost; ask which the buyer requires (`STYLE.md` — ask, don't assume).

## SSO — the first thing asked for
- **SAML 2.0 and OIDC** are the two protocols. OIDC is simpler and modern; **SAML is still what most
  large enterprises use**, so supporting only OIDC will block deals. Confirm which the buyer needs.
- **Buy this, don't build it.** SAML has genuinely dangerous implementation pitfalls (signature
  validation, XML canonicalization, assertion replay). Use a maintained library or an identity
  platform; a hand-rolled SAML verifier is an authentication bypass waiting to be found.
- **Per-tenant IdP configuration** — each customer brings their own provider (Okta, Entra/Azure AD,
  Google, Ping). This is tenant config (`saas`), not global config.
- **Decide these explicitly**, because each is a support burden if unplanned:
  - **JIT provisioning** — create the user on first successful login, or require pre-provisioning?
  - **Mixed auth** — can password login coexist with SSO, or does enabling SSO force it for the
    tenant? (Enterprises usually want it *forced* — an unforced bypass defeats their control.)
  - **Break-glass access** — if the IdP is down or misconfigured, how does an admin get in? Plan it
    before it happens, and log its use.
  - **Deprovisioning** — SSO alone doesn't revoke an existing session. Tie logout/expiry to it.
- **Test with a real IdP**, not only a mock — metadata, clock skew, and attribute mapping are where
  it breaks.

## SCIM & provisioning — automatic user lifecycle
- SCIM lets the customer's directory create, update, and **deactivate** users automatically. The
  deactivation half is the security value: an offboarded employee loses access without you being told.
- **Deactivate, don't delete** — their data and audit trail must survive; deletion breaks referential
  integrity and destroys the audit record.
- **Group-to-role mapping** is what customers actually want (their AD group → your role). Design roles
  so this mapping is possible.
- SCIM is a spec with real conformance details; **fetch the current spec and the target IdP's quirks
  via `learn`** rather than guessing field semantics.

## RBAC — model it before you need it
- **Roles → permissions → checks.** Never check a role name in business logic (`if role === "admin"`);
  check a permission. Role names change per customer; permissions are stable. Same principle as plan
  entitlements (`saas`) — often the same mechanism.
- **Custom roles are an enterprise ask** — flat fixed roles (admin/member) hit a wall fast. Design so
  a tenant can compose roles from permissions even if you ship only presets initially.
- **Enforce server-side, per request**, on the object being acted upon — not only at the route. The
  common hole is a correct route check with no ownership check on the record id.
- **Least privilege by default**; new permissions default to off, or every upgrade quietly grants access.

## Audit logs — "who did what, when"
- **Append-only and tamper-evident.** An audit log a tenant admin can edit or delete is not an audit
  log. Separate storage and permissions from application data.
- **Every entry:** actor (including impersonation — the *real* actor and the impersonated one), action,
  target object, timestamp with timezone, source IP/user agent, tenant, and outcome (success *and*
  denied — failed attempts are often the interesting ones).
- **Log the security-relevant set**: auth events, permission and role changes, data export, deletion,
  configuration changes, admin/support access. Not routine reads, or it becomes unusable noise.
- **Retention has to be deliberate and stated** — buyers ask "how long?". It's a contractual answer.
- **Make it exportable** (API or SIEM feed). Large customers ingest it into their own tooling; an
  audit log they can only view in your UI has limited value to them.
- **Never log secret values or full sensitive payloads** (`GIT.md`) — log what changed, not the content.

## Data residency & regional deployment
- **Residency means the data physically stays in a jurisdiction** — a legal requirement in some
  markets, not a preference. Confirm what's actually required: storage location, processing location,
  backups, *and* logs (logs are the commonly forgotten one).
- **Region-per-deployment is the honest architecture** — a full stack per region with tenant→region
  routing. Trying to keep one global database "mostly" in-region does not satisfy a real requirement.
- **Cross-region features break under residency**: global search, aggregate analytics, a single admin
  view. Decide what stays regional and what is genuinely global (usually only metadata).
- Subprocessors count — a third-party SDK sending data outside the region violates residency just as
  surely (`integrations`, `compliance`).
- This is an expensive architectural commitment. **ADR it** (`architecture`) and cost it before promising.

## Security questionnaires & vendor review
- These arrive as long spreadsheets (SIG, CAIQ, or a bespoke one). Most questions map to controls you
  either have or don't.
- **Answer honestly.** "Planned, Q3" is acceptable and survives scrutiny; a false "yes" surfaces during
  a pen test or audit and destroys the deal plus the relationship.
- **Keep answers in one maintained place** and reuse them — the same questions recur across deals.
- **Common blockers worth having ready:** encryption at rest and in transit, MFA on internal access,
  a documented incident-response process, backup *and tested restore*, access reviews, vendor/subprocessor
  list, secure SDLC evidence (code review, dependency scanning — `secops`), and a recent penetration test.
- **Penetration test** — enterprises frequently require a recent third-party one. Budget time to fix
  findings, not just to run it.

## SLAs, status, and support
- **Don't promise an SLA you can't measure.** Define uptime precisely (what counts as down, measured
  from where, excluding what), and instrument it before it's contractual (`infra` for monitoring).
- **A public status page with incident history** is a standard expectation; buyers check it.
- **Support tiers with response times** are an engineering commitment too — an on-call rotation must
  exist to back a 1-hour response.
- **Maintenance windows and change notification** — enterprises want advance notice of breaking changes
  and a deprecation policy for APIs (`release-strategy`).

## Guardrails
- **Ask which requirements the deal actually has** before building — the full list is expensive and
  often only two or three items are blocking (`STYLE.md`).
- **Never hand-roll SAML or crypto**; use maintained libraries or a platform. Fetch current setup via `learn`.
- **Never claim compliance or certification** — this skill builds capability and flags gaps only
  (`compliance` owns the regulatory framing; an auditor certifies).
- **Never assert a standard's current control set or an IdP's current API from memory** → `learn`,
  cite source + date, mark unverified claims `Needs-validation`.
- **Never output a secret value or real customer data** (`GIT.md`).
- **Residency, SSO enforcement, and RBAC models are ADR-worthy** (`architecture`) — expensive to
  reverse, and the reasoning must outlive the people who chose it.
