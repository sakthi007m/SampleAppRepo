---
name: api-tooling
description: Work an API contract with real tooling — OpenAPI/Swagger specs, Swagger UI, Postman and Bruno/Insomnia collections, generated typed clients and server stubs, mock servers, contract testing between a frontend and backend, environment and auth setup for collections, and keeping the spec honest against the running code. Use for "set up Swagger", "write a Postman collection", "generate a client from OpenAPI", "the API docs are wrong", "mock this endpoint", "contract test between FE and BE". Detects the existing spec and tooling first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# API tooling (spec, collections, clients, mocks)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain
English). This skill carries the **durable method** — how to keep a contract honest and usable. For
**tool specifics** (a Swashbuckle option, Postman's current scripting API, an OpenAPI 3.1 detail),
route to `learn`. **Method here; current facts via `learn`.** API *design* (status codes, versioning,
idempotency) lives in `backend`; this skill is about the **tooling around** that contract.

## The one rule that matters
**The spec must be generated from, or verified against, the running code.** A hand-written spec that
drifts is worse than no spec — it makes the frontend build against an API that doesn't exist, and the
bug surfaces at integration time when it's expensive. Every choice below serves that rule.

## Step 0 — Detect what exists
Don't add a second tool alongside one they already use.

| What | Where |
|---|---|
| OpenAPI spec | `openapi.json`/`.yaml`, `swagger.json`, a `/swagger/v1/swagger.json` route, `docs/api/` |
| Generator (.NET) | `Swashbuckle.AspNetCore` or `Microsoft.AspNetCore.OpenApi` in `*.csproj` → `dotnet` |
| Generator (Node) | `swagger-jsdoc`, `@nestjs/swagger`, `fastify-swagger`, `zod-to-openapi`, tRPC (no OpenAPI by default) |
| Generator (Python) | FastAPI (built in at `/openapi.json`), `drf-spectacular` (Django) → `python` |
| Generator (Java) | `springdoc-openapi` |
| Collections | `*.postman_collection.json`, `*.bru` (Bruno), `*.http`/`.rest` files, `insomnia*.json` |
| Client generation | `openapi-typescript`, `orval`, `openapi-generator`, `nswag`, `kiota` config files |
| Contract tests | Pact files, `spectral.yaml` (linting), schema assertions in the test suite |

## Spec-first vs code-first
Both are valid; pick one deliberately and say which.

- **Code-first** (annotate the code, generate the spec) — the default for most teams. The spec can't
  drift because it's derived from the handlers. Weakness: the API gets designed by accident, one
  endpoint at a time.
- **Spec-first** (write the OpenAPI document, generate stubs and clients from it) — better when
  multiple teams build against the contract in parallel, or the API is a product. The spec becomes the
  agreed interface before anyone writes a handler. Weakness: needs discipline to keep the
  implementation conformant — add a conformance check in CI.

**In a multi-project folder (a UI and a backend), the spec is the seam.** Generating the frontend's
types from the backend's spec removes the single largest source of FE/BE bugs — hand-written types on
both sides that silently diverge.

## A spec worth having
A generated spec is a starting point, not a finished one. Make it actually useful:

- **Every endpoint documents its error responses**, not just `200`. A spec listing only the happy path
  teaches clients nothing about `400`/`401`/`403`/`404`/`409`/`429` — and those are what breaks in
  production. Document the shared error shape once and reference it.
- **Real examples on requests and responses.** An example is worth more than a schema for a human
  reading the docs, and it feeds mock servers.
- **Accurate nullability and required fields.** "Optional in the spec, always present in reality" (or
  the reverse) is the most common drift, and it turns into a null crash in the client.
- **Named, reusable schemas** (`components/schemas`) instead of repeated inline objects — otherwise a
  generated client produces a dozen near-identical types.
- **Auth described** — the security scheme, where the token goes, and which endpoints are public.
- **Version the spec alongside the API** and keep it in source control so changes appear in review.
- **Lint it in CI** (Spectral or equivalent) — catches missing descriptions, inconsistent naming, and
  undocumented responses before they reach consumers.

## Swagger UI and docs pages
- **Serve interactive docs in development**; in production, decide deliberately. A public Swagger UI
  on an internal API is reconnaissance for an attacker — gate it behind auth or disable it, and never
  let it expose internal-only endpoints (`backend`).
- **"Try it out" needs working auth** — configure the security scheme so a developer can paste a token
  and actually call the endpoint. A docs page that can't make a real call gets ignored.
- **Never put a real credential in an example or a committed spec** (`GIT.md`).

## Collections (Postman, Bruno, Insomnia, `.http` files)
- **Commit the collection to the repo** so it's versioned with the code and reviewable. Postman's
  cloud-only workspace is invisible to code review; export it. **Bruno and `.http` files are
  plain-text and diff cleanly** — prefer them when the team wants collections in git.
- **Environments hold values; the collection holds only variable names.** `{{baseUrl}}`,
  `{{authToken}}` — and the environment file with real values is **git-ignored**. Commit an example
  environment with empty values, the same discipline as `.env.example` (`GIT.md`).
- **Automate token acquisition** — a pre-request script that logs in and stores the token beats
  pasting a fresh JWT every hour. This is the difference between a collection people use and one they
  abandon.
- **Order requests as a real flow** (create → read → update → delete), chaining ids from previous
  responses, so the collection doubles as a smoke test.
- **Add assertions**, not just requests. A collection with status/schema checks can run in CI
  (`newman` for Postman, `bru run` for Bruno) as a lightweight integration test (`ci-cd`).
- **Keep it in sync** — a collection that 404s on half its requests is abandoned. Generating it from
  the OpenAPI spec avoids hand-maintenance.

## Generated clients — write types once
- **Generate the frontend's API types and client from the spec**, don't hand-write them. Hand-written
  types are a copy of the contract that drifts the moment the backend changes, and nothing tells you.
- **Regenerate in CI** and fail the build on an uncommitted diff — that turns a silent breaking change
  into a red build on the PR that caused it.
- **Common generators:** `openapi-typescript` (types only, lightweight), `orval`/`openapi-generator`
  (client + hooks), `nswag`/`kiota` (.NET). Pick by what the repo needs; confirm current options via
  `learn`.
- **Generated code is not edited by hand** — put it in a clearly-named folder, exclude it from lint
  where noisy, and treat it as build output.
- **Typed end-to-end alternatives** — tRPC or GraphQL codegen give type safety without OpenAPI when
  both ends are yours and same-language. They don't help a third-party consumer; OpenAPI does.

## Mocking
- **Mock from the spec** so the mock can't disagree with the contract (Prism, Postman mock servers,
  MSW seeded from generated types).
- **Use mocks to unblock the frontend** while the backend is being built — that's the point of
  spec-first.
- **Never let mocks be the only integration test.** A green suite against a mock proves the client
  matches the *spec*, not the *server*. You need at least one test against the real thing.
- **MSW for frontend tests** — intercepts at the network layer, so components under test exercise the
  real fetch path (`testing`).

## Contract testing — catch drift before deploy
The failure to prevent: the backend changes a field, all its tests pass, all the frontend's tests pass
against mocks, and integration breaks in staging.

- **Cheapest useful check:** validate real responses against the spec's schema in the backend's
  integration tests. If the handler stops matching its own documented schema, the build goes red.
- **Consumer-driven contract testing** (Pact) when several consumers depend on one provider and you
  need to know *which* consumer a change breaks. Real setup cost — justified with multiple teams, not
  for a single UI plus a single API.
- **Spec-diff on every PR** — regenerate the spec and diff it. A breaking change (removed field,
  narrowed type, new required field) should require an explicit decision, not slip through.
- **Additive changes are safe; removals and narrowing are not.** New optional field → fine. Removing a
  field, renaming it, making an optional field required, or changing a type → breaking, needs
  versioning and a deprecation window (`backend`).

## Guardrails
- **Detect the existing spec and tooling first**; extend it rather than introducing a parallel one.
- **Never assert a tool's current API or option from memory** → `learn`, cite source + date, mark
  unverified `Needs-validation`.
- **Never commit credentials, tokens, or a populated environment file** — variable names only, with a
  git-ignored values file and a committed example (`GIT.md`).
- **Never claim the spec matches the code without checking** — read the handlers or run the request.
  An unverified "the docs look right" is exactly the drift this skill exists to prevent.
- **Ask before calling a non-local API** with a request that writes, and never point a collection at
  production without explicit confirmation.
- **Run what you can** — regenerate the client, run the collection, run the contract tests — and report
  the real output (`ENGINEERING.md` auto-verify).
