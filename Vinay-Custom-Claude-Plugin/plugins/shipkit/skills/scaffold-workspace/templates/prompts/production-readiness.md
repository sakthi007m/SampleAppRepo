# Prompt: production-readiness review (pre-deploy gate)

Before shipping a non-trivial change, walk this checklist. It's a **gate, not a score** — each
item is pass / fail / N-A with a one-line reason. No percentages; a single unaddressed blocking
item means not-ready.

## Checklist

**Correctness & tests**
- [ ] The change is verified end-to-end (real flow exercised, not just typecheck) — see
      `prompts/mobile-e2e-and-run.md` if mobile/web E2E applies.
- [ ] Meaningful cases covered by tests at the right level (unit / integration / E2E).
- [ ] Edge cases named and handled (null/empty/huge input, offline/slow network, auth expiry,
      duplicate/retried requests, partial failure).

**Failure & recovery**
- [ ] Errors handled explicitly — no silent catches; user sees a sensible state on failure.
- [ ] Retried/duplicated operations are idempotent where it matters.
- [ ] Rollback / revert path is clear (and a feature flag exists if the change is risky).

**Observability**
- [ ] Logs — the change emits enough to answer "what happened?" on failure (no secrets logged).
- [ ] Metrics — the thing worth measuring is measured (success/error rate, latency if relevant).
- [ ] Alerts — if this can break in a user-visible way, there's a signal someone would notice.

**Security** (delegate to `security-reviewer` for anything non-trivial)
- [ ] No secrets committed; authn/authz enforced server-side; input validated at the boundary;
      no new data exposure.

**Performance & scale**
- [ ] No obvious N+1, unbounded list, or blocking work on the hot path; bundle impact considered.
- [ ] Behaves acceptably if traffic/data grows (thought through, even if not load-tested).

**Fit & docs**
- [ ] Matches repo conventions; understandable to the next dev; non-obvious choices have a one-line
      "why" or an ADR entry in `investigations/`.

## Output
List each section's status and any FAIL items with the one-line reason and fix. End with a
qualitative verdict: **ready / ready-with-follow-ups / not ready** + the blocking items. No score.
