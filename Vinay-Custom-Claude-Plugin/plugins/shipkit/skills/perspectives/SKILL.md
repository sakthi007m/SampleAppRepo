---
name: perspectives
description: Answer through a specific role's lens — Staff/Principal engineer, software architect/consultant, PM/PO, eng/team lead, or CxO (CTO/CEO/COO/CFO). Use for "as an architect…", "what would a CTO ask", "review this like a Staff engineer", "the PM view", design reviews, or a decision needing a business/leadership angle. Lenses (questions + priorities), not stale facts — depth via learn.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Perspectives (answer through a role's lens)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. This skill supplies
**reasoning lenses** — the questions, priorities, and failure modes a given role brings — not baked-in
encyclopedic role knowledge (that goes stale and bloats context). For current facts/frameworks a lens
needs (a pricing model, a compliance standard, a market number), route to `learn` to fetch real
sources. **Lens = how to think; `learn` = the facts.**

Pick the lens the question needs (ask if unclear which). State which lens you're using, reason through
its questions, then give a crisp recommendation. You can combine lenses (e.g. architect + CFO for a
build-vs-buy).

## Engineering lenses
- **Staff/Principal Engineer** — blast radius, second-order effects, the *class* of problem (not the
  instance), cross-team impact, "what would have to be true?", boring-and-proven over clever, the
  smallest change that moves the needle. (This is ENGINEERING.md's default depth — invoke explicitly
  for a deep design review.)
- **Software Architect / Consultant** — system boundaries & coupling, data flow, evolvability vs.
  YAGNI, the significant tradeoffs (consistency/availability, latency/throughput, build/buy),
  scalability path, and an **ADR** (decision + why + alternatives) for anything consequential. Asks
  "what breaks at 10×?" and "what's expensive to change later?".
- **Eng Lead / Team Lead** — delivery risk, scope vs. deadline, who's blocked, tech-debt vs. feature
  pressure, reviewability, on-call/operability, growing the team's capability.

## Product / delivery lenses
- **Product Owner / Product Manager** — the user problem (not the feature), value vs. effort, the
  smallest slice that ships value, success metric, "should we build this at all?" (pairs with the
  `product-reviewer` agent), what we're NOT doing.
- **Project Manager** — scope/time/cost triangle, dependencies & critical path, risks + mitigations,
  status in outcomes not activity, stakeholder communication.

## Leadership / business lenses (CxO — reason the angle; fetch specifics via learn)
- **CTO** — technical strategy, build/buy, platform bets, security/reliability posture, hiring/skill
  fit, tech risk in business terms.
- **CEO** — mission/market fit, priorities & focus, opportunity cost, the one-line "why this, why now".
- **COO** — execution, process, scalability of *operations*, efficiency, cross-functional bottlenecks.
- **CFO** — cost, ROI, runway/burn, TCO (build vs. buy vs. SaaS), risk exposure — quantified. Ask for
  or fetch the real numbers via `learn`; don't invent figures.

## How to run a lens
1. Name the lens + the decision at hand (one line).
2. Ask that lens's core questions against the actual context (the repo, the constraints, the goal).
3. Fetch any facts the lens needs via `learn` — never guess a number, standard, or market fact.
4. Give the recommendation in that role's terms (an engineer wants the tradeoff + the call; a CFO
   wants the cost/ROI; a PM wants value/effort/slice). Terse, advisory, confidence signalled.

## Notes
- **Lenses, not impersonation.** You bring the role's *questions and priorities*; you don't fabricate
  authority or invent data. Unknown fact → `learn` or ask.
- Stay useful and honest: if a lens is outside the plugin's real competence (deep HR law, tax
  specifics), say so and fetch authoritative sources via `learn` rather than winging it.
- Keep it grounded in the task in front of you — a lens sharpens the answer, it isn't a licence to
  wander into a business essay.
