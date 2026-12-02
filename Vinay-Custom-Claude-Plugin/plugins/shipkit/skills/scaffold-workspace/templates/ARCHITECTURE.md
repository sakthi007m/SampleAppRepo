# Architecture — {{PROJECT_OR_WORKSPACE_NAME}}

How this system is built and why. Read-on-demand reference — `CLAUDE.md` links here.

<!-- SKELETON: the scaffolder fills this from the DETECTED code, not from assumptions. Every claim
     needs evidence in the repo (a file, a config, a dependency). Can't verify something? Write
     "unverified" rather than guessing. Omit any section that doesn't apply — no empty headings. -->

**Last updated:** {{DATE}} · **Verified against:** {{COMMIT_SHA_OR_BRANCH}}

## What this system does

{{ONE_PARAGRAPH: the purpose in plain words — who uses it and what job it does for them. From the
README/docs/user, not invented.}}

## The pieces

<!-- One row per deployable/runnable project. In a multi-project folder, EVERY sub-project gets a
     row — UI, backend, workers, and shared packages. -->

| Project | Type | Stack | Runs on | Talks to |
|---|---|---|---|---|
| `{{path}}` | {{web UI / mobile app / API / worker / shared package}} | {{framework + version}} | {{port / host / platform}} | {{what it calls}} |

## How they connect

```text
{{DIAGRAM: text-only, from real code. Show the request path and the data stores. e.g.

  browser ──HTTPS──> web (Next 15) ──REST /api──> api (FastAPI) ──SQL──> Postgres
                                                       │
                                                       └──enqueue──> worker ──> Redis
}}
```

{{ONE_LINE_EACH: the real integration points — the API base URL env var NAME, the auth mechanism,
the message queue, any third-party service. Names only, never secret values.}}

## Data

- **Stores:** {{engine + version, and what each holds — e.g. "Postgres 16 — all app data";
  "Redis — sessions + job queue"}}
- **Schema lives in:** {{migrations path / ORM models path}}
- **Migrations run by:** {{tool + command}}
- **Key entities:** {{the 3–6 core tables/collections and how they relate — not the full schema}}

## Request lifecycle

{{NUMBERED: trace one representative request end-to-end through the real code, with file:line proof.
This is the single most useful section for a new developer or a debugging session. e.g.
1. `web/app/orders/page.tsx:12` — server component fetches on render
2. `web/lib/api.ts:30` — adds the auth header, calls `${API_BASE}/orders`
3. `api/routes/orders.py:45` — validates, scopes the query by tenant
4. `api/repo/orders.py:22` — the SQL, indexed on `(tenant_id, created_at)`
}}

## Boundaries and rules

{{BULLETS: the architectural rules that must not be broken, with WHY. e.g.
- The UI never talks to the database directly — everything goes through the API.
- Tenant scoping is enforced in the repository layer, not per-query — a missed filter is a data leak.
- `packages/shared` must not import from any app.
}}

## Environments and config

| Environment | Where it runs | Notes |
|---|---|---|
| local | {{docker compose / native}} | {{how to start it — link SETUP.md}} |
| {{staging}} | {{host}} | {{what differs from prod}} |
| production | {{host}} | {{deploy trigger}} |

**Config:** {{how config is supplied — env vars, secret manager. List the key NAMES from
`.env.example`. Never values.}}

## Key decisions

<!-- Short log. A consequential decision belongs in a full ADR (docs/adr/) — link it here. -->

| Decision | Why | Date |
|---|---|---|
| {{what was chosen}} | {{the driver — a real constraint or number, not "best practice"}} | {{date}} |

## Known limits and risks

{{BULLETS: honest list — the SPOFs, the thing that breaks at 10x, the deliberate shortcuts, the
unverified assumptions. This is the section that saves the next person. Say "unknown" where it is.}}

## See also

- `CLAUDE.md` — rules and routing
- `SETUP.md` — getting it running
- `code/REPOS.md` — folder index
- `investigations/` — past bugs and their root causes
- {{docs/adr/ — full architecture decision records, if present}}
