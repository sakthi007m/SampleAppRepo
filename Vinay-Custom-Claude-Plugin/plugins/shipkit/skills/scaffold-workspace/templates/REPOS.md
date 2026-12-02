# Repo / Folder Index

Read-on-demand reference. {{ONE_LINE: is this one repo, a monorepo, or several projects side by side? which git host?}}

<!-- SKELETON: the scaffolder fills this from the detected layout. Use RELATIVE paths from the
     repo/workspace root only — never an absolute machine path. -->

```text
{{REPO_TREE: top-level layout, relative paths, 2–3 levels — e.g.
.
├── src/
│   ├── {{routes|screens}}/
│   ├── components/
│   └── ...
└── ...  }}
```

<!-- MULTI-PROJECT FOLDER: if this folder holds several projects (e.g. a UI and a backend, each its
     own project — possibly with its own .git), list them here FIRST, then give each its own section
     below. OMIT this table for a single project. -->

## Projects in this workspace

| Project | Type | Stack | Own git? | Start command |
|---|---|---|---|---|
| `{{path}}` | {{web UI / mobile / API / worker / shared}} | {{framework + version}} | {{yes/no}} | {{command}} |

## {{APP_OR_PACKAGE_NAME}} — the {{web|mobile}} app

| Path | What lives here |
|---|---|
| `{{src/routes-or-app}}` | {{routes / screens + navigation}} |
| `{{data-layer path}}` | {{data fetching: query hooks / API layer}} |
| `{{components path}}` | {{shared UI}} |
| `{{state path}}` | {{store / reducers, if any}} |
| `{{utils/services}}` | {{cross-cutting helpers, services}} |
{{OMIT IF NOT MOBILE:}}
| `android/` | native Android project (generated build output is gitignored) |
| `ios/` | native iOS project (`Pods/` gitignored) |

Key config files: {{package.json, tsconfig, framework config (next.config / app.config / metro),
eslint, env example}}.

<!-- OMIT THIS SECTION unless a backend/service project was detected. -->

## {{SERVICE_NAME}} — the {{API|service|worker}}

| Path | What lives here |
|---|---|
| `{{routes/controllers}}` | {{HTTP endpoints — the contract the UI calls}} |
| `{{services/domain}}` | {{business logic}} |
| `{{repo/data-access}}` | {{database access, queries}} |
| `{{models/entities}}` | {{schema / ORM models}} |
| `{{migrations}}` | {{schema migrations — tool: {{flyway/alembic/prisma/EF}}}} |
| `{{tests}}` | {{test suite — run with {{command}}}} |

Key config files: {{manifest (package.json / pyproject.toml / *.csproj / go.mod / pom.xml), framework
config, env example}}. **Data stores:** {{engine + what it holds}}.

<!-- IF MONOREPO: repeat the tables per app/package and note the workspace tool (pnpm/turbo/nx).
     IF SIBLING REPOS: note that each has its own git history, and that shared docs live at the
     workspace root (not inside one sub-repo). -->
