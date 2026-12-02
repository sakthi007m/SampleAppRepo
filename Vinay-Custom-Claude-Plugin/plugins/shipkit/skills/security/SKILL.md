---
name: security
description: Design and harden software against attack — threat modeling, OWASP risk classes, authentication and session design, object-level authorization (IDOR), input validation at trust boundaries, injection, SSRF, XSS, secrets management and rotation, cryptography choices and what never to hand-roll, supply-chain risk, secure defaults, and breach response. Use for "is this secure", "threat model this", "how should we store passwords", "we found a vulnerability", "harden this endpoint", "review our auth design". Advisory — reduces risk, never guarantees safety.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Security (design it in, don't bolt it on)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. This skill carries
the **durable method** — how to think about attackers, and the design decisions that decide whether a
bug becomes a breach. For **current specifics** (a CVE's status, a library's present API, a
provider's current recommendation), route to `learn` — advisories change weekly. **Method here;
current facts via `learn`.**

**Division of labour:** this skill is **design-time** — how to build it safely. The
**`security-reviewer` agent** is **review-time** — scanning a diff for known-bad patterns before merge.
`secops` owns the pipeline and operational side (scanning, SBOM, incident response). Use all three.

**Advisory.** This reduces risk; it never guarantees safety. Never tell a user something *is* secure —
say what threats a design does and does not address.

## Threat modeling — cheap, and skipped for no good reason
Before building anything handling money, personal data, or access control, spend ten minutes on four
questions. Write the answers into the ADR (`architecture`).

1. **What are we protecting?** The assets, ranked. Not "the app" — *this* data, *that* capability.
2. **Who wants it, and what can they already do?** An anonymous internet user, a logged-in customer, a
   customer's employee, a malicious tenant admin, a compromised third-party SDK, an insider with DB
   access. **Each is a different attacker with different starting privileges.**
3. **How would they get it?** Walk the trust boundaries — every point where data crosses from less
   trusted to more trusted. That's where controls belong.
4. **What happens if they do?** This ranks the work. A leak of session tokens and a leak of the
   marketing blog's draft posts are not the same problem.

**The most useful habit: assume each layer is already breached and ask what still holds.** If a stolen
API key gives total access, the design has no depth. If a SQL injection in one endpoint exposes every
tenant's data, isolation was doing nothing (`saas`).

## The trust boundary — the one concept that prevents most bugs
**Data is untrusted until it has been validated on the server, at the boundary it crosses.**

- **Client-side validation is UX, not security.** Anyone can send whatever they like directly to the
  API. Every rule enforced in the UI must also exist on the server.
- **Validate at the edge, then trust inward** — parse into a typed, known-good shape once (zod,
  class-validator, DTOs, pydantic), rather than re-checking the same field at every layer.
- **Allow-list, don't deny-list.** Enumerate what's permitted; blocking known-bad values loses to
  encoding tricks, unicode, and the case nobody thought of.
- **Other services and third-party webhooks are also untrusted** — verify signatures, validate payloads.
  "It's internal" is not authentication.

## Authentication — get the boring parts right
- **Never hand-roll password storage.** Use a modern memory-hard hash (argon2id/scrypt/bcrypt) via a
  maintained library. Never MD5/SHA-*, never your own salting scheme. Fetch current parameters via `learn`.
- **Prefer not storing passwords at all** — an identity provider or SSO removes a whole risk class
  (`enterprise`).
- **Sessions:** short-lived tokens, rotation on privilege change, real server-side revocation. A JWT you
  can't revoke is a liability once it leaks — if you use stateless tokens, keep lifetimes short and
  have a revocation path.
- **Cookies for browser sessions**: `HttpOnly` (JS can't read it), `Secure`, and `SameSite` set
  deliberately. Tokens in `localStorage` are readable by any XSS on the page.
- **MFA on anything privileged** — admin panels, support tooling, internal dashboards.
- **The forgotten surfaces:** password reset (tokens single-use, short-lived, and don't reveal whether
  an account exists), email change (confirm the *old* address too), account enumeration on signup and
  login timing, and rate limiting on all of them.

## Authorization — where real breaches come from
Authentication asks *who are you*; authorization asks *may you do this, to this object*. **The second
is where the exploitable bugs live.**

- **Check on the object, not just the route.** A valid session plus `GET /orders/12345` must verify
  *this user owns order 12345*. Missing that is an IDOR — historically the most common serious web
  vulnerability, and trivial to exploit by changing a number.
- **Enforce server-side, every request.** Hiding a button hides nothing.
- **Deny by default** — a new endpoint should be inaccessible until explicitly permitted. Opt-out
  security means the one route someone forgot is open.
- **Check permissions, not role names** (`enterprise`, `saas` — same mechanism as entitlements).
- **The bypass paths:** background jobs, admin/support endpoints, bulk operations, GraphQL resolvers
  reached through a nested field, and internal APIs assumed unreachable. Each needs the same check.

## Injection — parameterize, never concatenate
- **SQL:** parameterized queries or an ORM. Never string-concatenate user input — including into
  `ORDER BY`, `LIMIT`, or table names, where an allow-list is the only safe approach (`database`).
- **Command execution:** avoid shelling out with user input at all; if unavoidable, pass an argument
  array, never a constructed shell string.
- **NoSQL is injectable too** — an object where a string was expected can become a query operator.
  Validate types, don't just check presence (`database`).
- **XSS:** frameworks escape by default — the holes are `dangerouslySetInnerHTML`/`v-html`,
  `innerHTML`, and URLs built from input (`javascript:`). Sanitize with a maintained library; a
  Content-Security-Policy is the second layer for when one gets through.
- **SSRF:** any feature fetching a user-supplied URL can be aimed at internal services and cloud
  metadata endpoints. Allow-list destinations; block private ranges and redirects to them.
- **Path traversal:** never build a filesystem path from input without normalizing and confining it.

## Secrets — the failure that's always avoidable
- **Never in source, never in a commit, never in a client bundle, never in logs or URLs** (`GIT.md`).
  Anything shipped to a browser or device is public — including "private" env vars bundled at build time.
- **Config from the environment or a secret manager**, injected at runtime; keep `.env.example` (names
  only) as the documented contract.
- **A committed secret is compromised — rotate it, don't just delete it.** Git history keeps it, and
  scrapers find repos fast. Removing the line is not remediation.
- **Rotation must be possible without downtime** — dual-key support, or a rotation window. A secret
  that can't be rotated won't be, including after a suspected leak.
- **Scope every credential down**: read-only where reads suffice, per-service, per-environment.
  One shared admin key is a single point of total compromise.

## Cryptography — use it, don't invent it
- **Never design your own scheme, mode, or protocol.** Use vetted libraries and defaults; the failures
  are subtle and invisible in testing.
- **TLS everywhere**, including internal traffic. "It's behind the VPN" has repeatedly not been true.
- **Encryption at rest** protects a stolen disk or backup — it does not protect against an application
  bug that returns data to the wrong user. Know which threat each control covers.
- **Compare secrets in constant time**; a plain `===` on tokens leaks length and content through timing.
- **Randomness must be cryptographic** for anything security-bearing — `crypto.randomUUID`/
  `randomBytes`, never `Math.random()` for tokens, reset links, or ids.

## Dependencies & supply chain
- **Most of the shipped code isn't yours.** Audit regularly, patch known-vulnerable packages promptly
  (`deps`), and prefer fewer, well-maintained dependencies.
- **Lockfiles committed**, builds reproducible. Install scripts run arbitrary code at install time —
  a compromised transitive package is a real, repeatedly-exercised attack path.
- **Typosquatting and sudden maintainer changes** are how packages get compromised; be deliberate about
  adding a new dependency for something small.
- Pipeline enforcement (scanning, SBOM, blocking builds) → `secops`.

## Secure defaults — make the easy path the safe one
Developers follow the path of least resistance; design so that path is safe.
- A helper that's safe by construction (a query builder that parameterizes, a fetch wrapper that
  attaches auth and validates) beats a documented rule people must remember.
- **Security that depends on remembering will eventually be forgotten** — enforce structurally
  (middleware, a base class, RLS, lint rules) rather than by convention.
- Security headers set once at the edge (CSP, HSTS, frame options, referrer policy) — fetch current
  recommended values via `learn`; they shift.

## Suspected breach — order matters
Per `ENGINEERING.md` (mitigate before forensics), but with security-specific steps:
1. **Contain** — revoke the credential, disable the account, block the path. Don't wait for certainty.
2. **Preserve evidence** — capture logs *before* they rotate; don't wipe the compromised instance.
3. **Assess scope** — what data, whose, over what window. This is the question every stakeholder asks.
4. **Rotate everything plausibly exposed**, not just the confirmed item.
5. **Disclosure is a legal question, not only technical** (`compliance`) — timelines are often mandated.
6. **Blameless postmortem** in `investigations/`, with the systemic fix.
**Never quietly patch a breach involving customer data.** Escalate to a human decision-maker.

## Guardrails
- **Never claim something is secure** — state which threats the design addresses and which it doesn't.
- **Never hand-roll crypto, password hashing, SAML, or session tokens** — maintained libraries only.
- **Never assert a CVE's status, a library's current API, or a header's recommended value from memory**
  → `learn`, cite source + date, mark unverified claims `Needs-validation`.
- **Never output a secret value**, even one found in the repo — report by name and location, and say
  it must be rotated (`GIT.md`).
- **Never test an exploit against production or shared infrastructure** (`RUNTIME.md`) — reproduce
  locally, and only against systems the user owns.
- **A finding involving customer data or a live exposure is escalated, not silently fixed.**
- Threat models and auth designs are **ADR-worthy** (`architecture`); record what was accepted as risk
  and why — future engineers must not undo a control they don't understand.
