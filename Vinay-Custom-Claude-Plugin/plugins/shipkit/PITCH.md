# shipkit — marketing pitches

> Internal pitch kit for sharing shipkit with the team. Pick the one that fits the audience/channel.
> **Internal pitch material** — written for sharing inside a team, not as public marketing.
> Keep in sync with the plugin: **v0.23.0 · 50 skills · 7 review agents.**
>
> **Before sending, fill the placeholders:** `<shared-path>` (the local path teammates install from)
> and `<our thing>` (a real system/idea your team would use as the demo).
>
> **This team's current values** (copy these into whichever pitch you send):
> - `<shared-path>` → `C:\GTS\claude-plugins`
> - `<our thing>` → *TBD — set your team's real demo idea here (e.g. "a patient appointment app").*

---

## 1. Headline (one line)

> **shipkit turns Claude Code into a senior frontend/mobile teammate — drop an idea and get a
> market-ready product plan, or just say "build / debug / ship" and it runs the right play.**
> One command: `/shipkit:work`.

---

## 2. Short teaser (busy channel — 3 lines)

> 🚀 Built us a Claude Code plugin: **shipkit**. Type `/shipkit:work`, then just say what you need —
> it plans, builds, debugs, reviews, ships, and even drafts your standup. Drop a raw idea and it
> orchestrates the whole thing into a market-ready product plan.
> Install: `/plugin marketplace add <shared-path>` → `/plugin install shipkit@internal-tools`.

---

## 3. Full pitch (mixed team — Slack/Teams)

**🚀 Built us an internal Claude Code plugin: `shipkit`**

One command — `/shipkit:work` — then just say what you need in plain English. It figures out the
right tool and does it. New sessions even remind you it's there — no command to memorize.

**The headline: drop an idea → get a market-ready product.**
`/shipkit:product I have an idea: <our thing>` orchestrates the whole journey in gated phases —
validate → define → design → plan → build the MVP → launch → **close the feedback loop** — pulling in
every role's lens (PM, architect, eng-lead, ops, QA, business, end-user) and generating the docs
(product plan, PRD, roadmap, test & launch plans). It won't let you build the wrong thing: nothing
gets built before the plan is approved.

**Why not just use plain Claude chat?** Because shipkit adds what a chat can't:
• **It knows our repos** — writes a `CLAUDE.md` so it stops re-learning our stack every session
• **It remembers across days** — tomorrow's fresh chat auto-loads what you did today (the memory lives
  in the repo's files, not the throwaway chat)
• **Consistent** — every dev runs the same gated flow (plan→build→review→test)
• **Version-accurate** — checks the version you *actually* have before advising
• **Safe by default** — blocks secret commits; DB access read-only unless you ask; pauses before risky steps

**Day-to-day:**
• Build a feature the right way — plan → build → review → test (with gates)
• **Deep debugging** — full-stack (a frontend bug that's really in the backend/DB), "it was fine
  before" → finds the exact commit, and races/leaks/flaky/native crashes
• **Performance** — profiles to find the *actual* bottleneck, fixes it, proves it got faster, explains why
• **Multi-repo aware** — FE+BE or a monorepo in one folder? It knows which is which
• Open PRs, upgrade deps safely, review accessibility & security

**Team & design:**
• **Standup / weekly status / retro** — auto-drafted from your git + PRs
• **System design** — *"design something like WhatsApp/Uber/UPI"* — right-sized, ends in an ADR

**Serious / enterprise work:**
• **Wire third-party SDKs safely** — Firebase, Supabase, Sentry, Datadog, Braze
• **Regulated domains** — healthcare/finance: audit logging, reconciliation, data residency,
  certification readiness (HIPAA/GDPR/SOC2) — advises on gaps, never fakes a "compliant" stamp
• **Internationalization + region-aware** — translations, RTL, per-region rollout & residency
• **Ship anywhere** — App Store/Play (TestFlight, tracks, pre-register, staged rollout) **and** TV,
  desktop, kiosk
• **Anything new** — an SDK or rule we don't cover? It fetches authoritative sources and acts

**Safe to adopt:** private (installs from our local path, nothing leaves the machine), enforces our git
rules, advisory-first, stays quiet in non-frontend repos.

*Honest bit: it's an accelerant, not autopilot — reviewers still review, and for compliance it flags
gaps but doesn't replace an auditor. Best on our React/Next/RN/Expo stack. Early but real — tell me
what's rough.*

**Get it:**
```
/plugin marketplace add <shared-path>
/plugin install shipkit@internal-tools
/shipkit:work
```

Try these: `what did I do this week?` → `debug <a real bug>` → `add Sentry` →
`I have an idea: <our thing>`.

---

## 4. For developers / engineers (workflow-first)

**shipkit — stop re-explaining your repo to the AI every session.**

`/shipkit:work` loads a senior teammate that already knows your stack (via a scaffolded `CLAUDE.md`)
and follows a real SDLC: **plan → build → review → test**, with gates.

- **Debug like a senior:** OODA loop, checks past investigations first, traces full-stack (FE→BE→DB),
  `git bisect`es regressions to the culprit commit, and handles races/leaks/flaky/native crashes.
- **Perf as diagnosis, not guesswork:** baseline → profile the real bottleneck → fix → re-measure →
  explain the tradeoff.
- **Version-aware:** it reads your installed React/Next/RN/Expo version and fetches *those* docs
  before advising — no stale answers.
- **Safe hooks:** can't commit secrets, can't edit generated dirs, DB is read-only unless you ask.

It's an accelerant, not autopilot — you still review. Best on React/Next/RN/Expo.

---

## 5. For leads / managers / chiefs (outcomes-first)

**shipkit — consistent, auditable AI-assisted delivery, from idea to market.**

- **Idea → market-ready product**, orchestrated in gated phases with a full doc trail (PRD, ADRs,
  roadmap, test/launch plans, feedback loop). Nothing gets built before the plan is approved — you get
  a decision record, not a black box.
- **Consistency at team scale** — every dev runs the same reviewed flow; output quality stops being a
  lottery. Standups, weekly status, and retros are auto-drafted from real git activity.
- **Guardrails that matter for client work** — no secrets in commits, read-only DB by default, clean
  auditable history, and **regulated-domain support** (HIPAA/GDPR/SOC2 gap-checks, audit logging,
  data residency) that advises engineering gaps *without* overclaiming compliance.
- **Ship anywhere** — stores (with staged rollout & pre-register), TV, desktop, kiosk.
- **Self-contained** — installs from a local path; nothing leaves the machine.

*Honest scope: an accelerant, not autopilot — human review and, for compliance, an actual auditor
remain in the loop. Strongest on our React/Next/RN/Expo stack.*

---

## Maintenance

When shipkit changes, update: the **version/skill count** header, any **new headline capability**,
and the **honest-scope** caveat. Keep the placeholders (`<shared-path>`, `<our thing>`) unfilled in
this file so each sharer fills them for their context.
