---
name: python
description: Write, run, test, and debug Python — project layout and virtual environments, dependency and packaging tools (uv/pip/poetry/conda), typing and linting (ruff/mypy), pytest and fixtures, async and concurrency (asyncio vs threads vs processes, the GIL), web frameworks (FastAPI/Django/Flask), data and scripting work, packaging and deployment. Auto-applies whenever the project contains Python files, and fetches library specifics via learn. Use for "write this script", "set up the venv", "why is this import failing", "add tests", "this is slow", "package this". Detects the interpreter version and tooling first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Python

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, root-cause, comment + verify rules)
and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English). This skill carries the **durable method**
— environments, layout, typing, testing, and the traps. For **library specifics** (a Django release's
API, FastAPI's current dependency syntax, a pandas method), route to `learn` — never assert them from
memory. **Method here; current facts via `learn`.** Pairs with `backend` (API/service design),
`database` (the data layer), `infra` (where it runs), and `testing` (the pyramid).

## When this applies (auto-trigger)
Apply automatically — no need to be asked — whenever the work touches Python. Detect via any of:
`*.py` files · `pyproject.toml` · `requirements*.txt` · `setup.py`/`setup.cfg` · `Pipfile` ·
`environment.yml` · `manage.py` · `tox.ini` · a `.venv/` directory. In a **multi-project folder**
(e.g. `frontend/` + `api/`), this applies to the Python sub-project only — confirm which one before
editing, and don't apply Python conventions to a sibling JS project.

## Step 0 — Detect the interpreter and tooling (never guess)
Per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`, detect first, state in one line.

| What | Where |
|---|---|
| Python version | `pyproject.toml` → `requires-python` · `.python-version` · `runtime.txt` · `python --version` |
| Dependency tool | `uv.lock` (uv) · `poetry.lock` + `[tool.poetry]` (poetry) · `Pipfile.lock` (pipenv) · `requirements.txt` (pip) · `environment.yml` (conda) |
| Lint / format | `[tool.ruff]` · `.flake8` · `[tool.black]` · `setup.cfg` |
| Types | `[tool.mypy]` · `pyrightconfig.json` · inline annotations |
| Tests | `[tool.pytest.ini_options]` · `pytest.ini` · `tox.ini` · a `tests/` directory |
| Framework | `manage.py` (Django) · `fastapi`/`flask` in deps · `celery` · `pandas`/`numpy` (data work) |

**Use the tool the repo already uses.** Adding poetry to a `uv` project, or pip-installing into a
poetry project, breaks the lockfile and the team's setup. Match, don't migrate — unless asked.

## Environments — the source of most "it works for me"
- **Always a virtual environment**, never the system interpreter. `python -m venv .venv`, or the
  project's tool (`uv venv`, `poetry install`). Installing into system Python breaks the OS on Linux
  and macOS.
- **Activate differs by OS** — `source .venv/bin/activate` (Linux/macOS) vs
  `.venv\Scripts\Activate.ps1` (Windows PowerShell). Hand over the right one for their machine
  (`infra` cross-OS).
- **`python` vs `python3` vs `py`** — Linux/macOS often need `python3`; Windows has the `py` launcher.
  Inside an activated venv, `python` is correct everywhere.
- **Pin dependencies with a lockfile** and commit it. A `requirements.txt` of unpinned names is not
  reproducible — an unrelated upstream release breaks the build on a random Tuesday.
- **Separate dev and runtime deps** (`[project.optional-dependencies]` or a `requirements-dev.txt`)
  so production doesn't ship pytest.
- **Never commit `.venv/`, `__pycache__/`, `*.pyc`, or `.env`** (`GIT.md`).

## Project layout
```
project/
  pyproject.toml         # deps, tool config, packaging — one file, prefer it
  src/mypkg/__init__.py  # src layout: prevents importing the wrong copy
  tests/                 # mirrors src structure
  .env.example           # key NAMES only, never values
```
- **Prefer the `src/` layout** — it forces you to test the *installed* package, catching packaging
  bugs that a flat layout hides until deploy.
- **`pyproject.toml` over `setup.py`** for anything new; it's the standard and holds tool config too.
- **Imports: absolute, not relative-walking** (`from mypkg.core import x`). Deep relative imports
  (`from ...utils import`) break when files move.
- **No import-time side effects** — a module that opens a DB connection or reads config at import
  makes everything untestable and slow to start. Do it in a function or on startup.

## Style, typing, and linting
- **Follow PEP 8** and let a tool enforce it — **ruff** (lint + format, fast) is the current default;
  black + flake8 is the older pairing. Never hand-format; never argue about it in review.
- **Type-annotate public functions** — parameters and return. Annotations are documentation the
  checker verifies, and they catch a real class of bug before runtime.
- **Run mypy or pyright** in CI. Start `--strict` on new code; on legacy code ratchet module by module
  rather than boiling the ocean.
- **Modern syntax when the target version allows** — `list[str]` over `List[str]`, `X | None` over
  `Optional[X]` (3.10+). Check `requires-python` before using it.
- **Dataclasses or Pydantic for structured data**, not bare dicts passed around. A dict with implied
  keys is an untyped contract that breaks silently.
- **f-strings** for formatting; `%` and `.format()` only where required (logging — see below).

## The traps that actually bite
These cause real, recurring bugs. Check for them in review.

1. **Mutable default arguments** — `def f(items=[])` shares one list across every call. Use
   `items=None` then `items = items or []`. The single most common Python bug.
2. **Late binding in closures/loops** — a lambda in a loop captures the *variable*, not its value.
   Bind with a default arg (`lambda x=x:`) or `functools.partial`.
3. **Bare `except:`** catches `KeyboardInterrupt` and `SystemExit` too. Catch specific exceptions;
   never swallow silently (`ENGINEERING.md` — no silent failures).
4. **Mutating a list while iterating it** — iterate a copy or build a new list.
5. **`is` vs `==`** — `is` is identity. Use it only for `None`, `True`, `False`.
6. **Shadowing stdlib names** — a local `random.py` or `types.py` breaks imports confusingly.
7. **Circular imports** — usually a sign the module boundary is wrong; move the shared piece out
   rather than deferring the import inside a function.
8. **Floats for money** — use `decimal.Decimal`. Same rule as `database`.
9. **Naive datetimes** — always timezone-aware, stored UTC (`datetime.now(timezone.utc)`).
10. **f-strings in logging** — `logger.info(f"...")` formats even when the level is off, and breaks
    log aggregation. Use `logger.info("user %s failed", user_id)`.

## Concurrency — pick the right one, know the GIL
The GIL means **threads do not speed up CPU-bound Python**. Choose by workload:

| Workload | Use | Why |
|---|---|---|
| I/O-bound, many waits (HTTP, DB) | **asyncio** | Thousands of concurrent waits, one thread. Needs async-native libraries throughout. |
| I/O-bound, blocking libraries | **threads** (`ThreadPoolExecutor`) | The GIL releases during I/O, so threads genuinely help here. |
| CPU-bound | **processes** (`ProcessPoolExecutor`) or native libs (numpy) | Separate interpreters sidestep the GIL. Note the IPC cost. |
| Long/scheduled background work | **a real queue** (Celery, RQ, Arq) | Survives restarts, retries, observable. See `backend`. |

- **Never call blocking code inside async** — one `time.sleep` or sync DB call freezes the whole event
  loop. Use `asyncio.to_thread` for unavoidable blocking calls.
- **Don't mix async and sync database drivers** in one path; pick one stack.

## Testing (pytest)
Verification is not optional — see the auto-verify rule in `ENGINEERING.md`. Level guidance → `testing`.

- **pytest, plain `assert`** — no `unittest` boilerplate needed.
- **Fixtures over setup methods**; scope them (`function`/`module`/`session`) deliberately — a
  session-scoped fixture with mutable state leaks between tests and creates order-dependent flakes.
- **`parametrize` instead of loops** in tests — each case reports separately.
- **Mock at the boundary you own** — patch where the name is *used*, not where it's defined. This is
  the most common reason a patch "doesn't work".
- **Test behavior, not implementation.** A test asserting internal call order breaks on every refactor.
- **Deterministic tests** — freeze time, seed randomness, never hit the real network. A flaky test is
  a broken test.
- **Coverage is a signal, not a goal.** 100% coverage of getters proves nothing; cover the branches
  that matter.

## Performance — measure, then fix
Per `ENGINEERING.md`, profile before optimizing. Python-specific order:
1. **Profile** (`cProfile`, `py-spy` for a live process) — find the real hotspot.
2. **Fix the algorithm/data structure first** — a `list` membership test in a loop should be a `set`.
   This beats every micro-optimization.
3. **Fix the N+1** — usually the ORM, not Python (`database`).
4. **Vectorize** with numpy/pandas rather than looping row-by-row, for data work.
5. **Then** consider C extensions, `functools.lru_cache`, or a different runtime.
- **Generators over lists** for large sequences — constant memory instead of loading everything.
- **Don't build strings with `+=` in a loop** — join a list.

## Web frameworks (route specifics to learn)
Design method lives in `backend`; framework detail is fetched. Quick orientation only:
- **FastAPI** — async-first, Pydantic validation, generated OpenAPI. Good default for new APIs.
- **Django** — batteries included (ORM, admin, auth, migrations). Best when you want the whole stack.
- **Flask** — minimal; you assemble the pieces.
- Common to all: validate at the boundary, never trust client input, scope every query by owner/tenant,
  put secrets in the environment (`backend`, `GIT.md`).

## Guardrails
- **Detect the Python version and the repo's tooling first**; match them. Don't introduce a second
  dependency manager.
- **Never assert a library's current API from memory** → `learn`, cite source + date, mark unverified
  claims `Needs-validation`.
- **Run the project's own checks after changes** — its lint, type check, and tests. Report actual
  output; never claim a pass you didn't run (`ENGINEERING.md` auto-verify).
- **Ask before installing anything** into the environment or changing the lockfile — it's shared state.
- **Never output a secret value**; key names only (`GIT.md`).
- **Comments follow the plugin standard** — 1–2 lines, plain English, *why* not *what*. Docstrings on
  public functions state purpose, args, and return; don't restate the signature.
