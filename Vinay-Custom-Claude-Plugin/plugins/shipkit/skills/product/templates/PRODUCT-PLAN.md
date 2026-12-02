# Product plan — {{PRODUCT_NAME}}

> Living index. Links the other docs; updated as each phase gate passes.
> Status: {{PHASE}} · Last updated: {{DATE}}

## 1. Idea & validation (Phase 0)
- **Problem:** {{who has it, how painful}}
- **Users:** {{primary + secondary}}
- **Value / why now:** {{the core value}}
- **Market:** {{who else solves it — with sources}}
- **Riskiest assumption:** {{the thing that, if false, kills it}}
- **Verdict:** {{continue / pivot / stop — one line why}}

## 2. Product definition (Phase 1)
- **Jobs-to-be-done:** {{top 3}}
- **MVP slice (ruthlessly minimal):** {{the smallest thing that delivers the core value}}
- **Non-goals (explicitly out):** {{what we're NOT doing}}
- **Success metrics:** {{how we'll know it works}}
- **Constraints:** platforms {{web/mobile/TV/desktop/kiosk}} · regions {{}} · compliance {{}}
- → see `PRD.md`

## 3. System design (Phase 2)
- **Stage:** {{startup MVP / mid / enterprise}} · **Shape:** {{monolith / services / …}}
- **Stack:** {{fetched/decided}} · **Key SDKs:** {{via integrations}}
- **Cross-cutting:** compliance {{}} · i18n/region {{}} · data {{SQL/NoSQL/local-first}}
- → see ADRs in `docs/adr/` and `SYSTEM-DESIGN.md`

## 4. Delivery plan (Phase 3)
- **Backlog / first stories:** {{sequenced by value × risk}}
- → `ROADMAP.md` · `TEST-PLAN.md` · `LAUNCH-PLAN.md`
- **Top risks (all roles) + mitigations:** {{dev / ops / business / legal}}

## 5. Build & launch (Phases 4–5)
- **MVP increments shipped:** {{}}
- **Launch:** channel {{}} · rollout {{staged/region}} · date {{}}

## 6. Feedback loop (Phase 6)
- → `FEEDBACK-LOOP.md` — what's measured, where it goes, who acts
- **Current top signals → backlog:** {{}}

## Role check (nothing unaddressed)
PM/owner · architect · eng-lead · engineer · ops/SRE · QA · security/compliance · business/CxO · end-user
- **Open concerns by role:** {{any lens whose worry isn't handled = a risk}}
