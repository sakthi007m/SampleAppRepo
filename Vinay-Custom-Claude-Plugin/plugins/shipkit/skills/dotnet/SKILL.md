---
name: dotnet
description: Full-stack .NET — ASP.NET Core web APIs and MVC, minimal APIs, Entity Framework Core, authentication and identity, Blazor (Server/WebAssembly), MAUI for mobile and desktop, WPF/WinForms/WinUI on Windows, worker services and background jobs, SignalR, dependency injection and configuration, async/await correctness, testing with xUnit, and publishing cross-platform to Windows/Linux/macOS or containers. Also covers pairing a .NET backend with a React/Next/Vite/React Native frontend. Auto-applies whenever the project contains .NET files, and fetches version specifics via learn.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# .NET (full stack)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, root-cause, comment + auto-verify
rules) and `${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English). This skill carries the **durable
method** — project shape, DI, EF Core, async correctness, and the traps. For **version specifics**
(what landed in a given .NET release, a current API signature, today's MAUI target platforms), route
to `learn` — .NET ships yearly and the docs are versioned. **Method here; current facts via `learn`.**
Pairs with `backend` (API design method), `database` (the data layer), `infra` (deploy),
`api-tooling` (Swagger/Postman), and `desktop` (packaging a desktop app).

## When this applies (auto-trigger)
Apply automatically whenever the work touches .NET. Detect via: `*.csproj` / `*.fsproj` / `*.vbproj` ·
`*.sln` / `*.slnx` · `Program.cs` · `appsettings.json` · `global.json` · `Directory.Build.props` ·
`*.cs` files. In a **multi-project folder** (e.g. `web/` React + `api/` .NET), this applies to the
.NET project only — never apply C# conventions to a sibling JS app.

## Step 0 — Detect the version and shape (never guess)
Per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`. **The .NET version changes the correct answer** — minimal
APIs, top-level statements, nullable defaults, and EF behaviors all differ by release.

| What | Where |
|---|---|
| Target framework | `*.csproj` → `<TargetFramework>` (`net8.0`, `net9.0`, `net10.0`) — **the single most important detection** |
| SDK pin | `global.json` → `sdk.version` · `dotnet --list-sdks` |
| App type | `<Project Sdk="...">` — `Microsoft.NET.Sdk.Web` (ASP.NET), `.Razor`/Blazor, `Microsoft.NET.Sdk` (library/console); `<OutputType>WinExe</OutputType>` (desktop); `<UseMaui>` (MAUI) |
| Nullable / implicit usings | `*.csproj` → `<Nullable>`, `<ImplicitUsings>` |
| Packages | `<PackageReference>` — EF Core, Serilog, MediatR, AutoMapper, FluentValidation, Swashbuckle |
| Startup style | `Program.cs` — top-level minimal hosting vs the older `Startup.cs` pair |
| DB provider | `UseSqlServer` / `UseNpgsql` / `UseSqlite` / `UseCosmos` → then `database` |
| Tests | `*.Tests.csproj` — xUnit / NUnit / MSTest |

**.NET Framework (4.x) is not .NET (Core/5+).** If you see `packages.config`, `web.config`, or
`<TargetFramework>net48</TargetFramework>`, it's the legacy Windows-only framework — much of the
modern guidance below doesn't apply. Say so and fetch legacy specifics via `learn`.

## Project shape
- **One project per deployable + libraries by concern**, not one giant project. A typical API:
  `Api` (endpoints/controllers) → `Application` (use cases) → `Domain` (entities/rules) →
  `Infrastructure` (EF, external services). Dependencies point **inward**; `Domain` references nothing.
- **Don't cargo-cult Clean Architecture onto a small app.** Four projects for a CRUD service with three
  endpoints is overhead. Start with one project and split at a real seam (`architecture`).
- **`Directory.Build.props`** for settings shared across projects (nullable, warnings-as-errors,
  analyzers) so they can't drift per project.
- **Enable nullable reference types** (`<Nullable>enable</Nullable>`) on anything new. It converts a
  whole class of `NullReferenceException` into compile errors.
- **Treat warnings as errors in CI** — an ignored warning list is a bug backlog nobody reads.

## ASP.NET Core — APIs
Design method lives in `backend` (contracts, status codes, versioning, idempotency). .NET specifics:

- **Minimal APIs vs controllers** — minimal APIs for small/focused services and fewer ceremony layers;
  controllers when you want filters, model binding conventions, and a familiar structure at scale.
  Both are first-class; pick one per project and stay consistent.
- **Model binding + validation at the boundary** — data annotations or FluentValidation. **Never trust
  the client**; validate server-side always (`backend`).
- **Use DTOs, never expose EF entities directly** from an endpoint. Returning entities leaks the schema,
  drags lazy-loaded graphs into serialization, and creates **over-posting** vulnerabilities where a
  client sets a field it shouldn't (`IsAdmin`). This is a recurring real bug.
- **`ProblemDetails` (RFC 7807)** for error responses — a standard shape every client can parse.
- **Middleware order matters** and is a common silent bug: exception handling first, then HTTPS
  redirection, static files, routing, CORS, **authentication before authorization**, then endpoints.
  Getting auth/authz backwards produces 401s that look like 403s and vice versa.
- **Health checks** — separate liveness from readiness (`infra`).
- **API docs** — the OpenAPI/Swagger setup differs by .NET version (built-in vs Swashbuckle);
  confirm which for their target via `learn`, then see `api-tooling`.

## Dependency injection and configuration
- **Register by lifetime, deliberately:** `Singleton` (stateless, thread-safe, app-lifetime) ·
  `Scoped` (one per request — where `DbContext` belongs) · `Transient` (new every resolve).
- **The captive dependency bug** — injecting a `Scoped` service into a `Singleton` captures the first
  request's instance for the app's lifetime. With a `DbContext` this causes cross-request data bleed
  and threading errors. The DI container's scope validation catches it in development; keep it on.
- **`IOptions<T>` for configuration**, bound from `appsettings.json` + environment + user secrets.
  Validate options at startup so a misconfiguration fails fast instead of at 3am.
- **Configuration precedence** — later sources win (appsettings → appsettings.{Environment} →
  environment variables → command line). **Secrets never live in `appsettings.json`**; use user
  secrets locally and a secret manager in production (`infra`, `GIT.md`).
- **Prefer constructor injection.** A service locator (`GetService` scattered in code) hides
  dependencies and defeats testability.

## Entity Framework Core
Data-layer method (indexing, migrations, pooling, slow queries) lives in `database`. EF specifics:

- **`DbContext` is scoped and not thread-safe.** Never share one across threads or `await` two
  operations on it concurrently — a very common source of "A second operation started on this context"
  errors. Use `IDbContextFactory` for background work and Blazor Server.
- **N+1 is the top EF performance bug.** Loading a list then touching a navigation property per row
  issues one query per row. Fix with `.Include()` / projection — not with a bigger server.
- **Project to what you need** (`.Select(x => new Dto { ... })`). Loading full entities to read two
  columns wastes I/O and memory.
- **`AsNoTracking()` for read-only queries** — skips change-tracking overhead, meaningfully faster on
  lists.
- **Know when the query executes.** `IQueryable` composes in the database; the moment you call
  `.ToList()`, `.AsEnumerable()`, or iterate, it materializes. Filtering *after* materializing pulls
  the whole table into memory — a classic accidental table scan.
- **Migrations** — `dotnet ef migrations add` / `database update`. **Review the generated migration
  before applying**; EF can emit a destructive column drop from an innocent-looking model change.
  Follow expand→migrate→contract for a running app (`database`).
- **Don't auto-migrate on startup in production** — concurrent instances race, and a bad migration
  takes the app down with no gate. Run migrations as a deliberate deploy step (`ci-cd`).
- **Watch the SQL EF generates** (log it in development). Most "EF is slow" turns out to be one
  specific query you can see.

## Authentication and authorization
Method (authn vs authz, ownership checks, token handling) is in `backend`. .NET specifics:
- **ASP.NET Core Identity** for user accounts, or an external provider (Entra ID, Auth0, Keycloak)
  via OpenID Connect — prefer the provider for anything beyond simple cases (`integrations`).
- **JWT bearer validation** — validate issuer, audience, lifetime, **and the signing key**. Confirm
  the current configuration shape for their .NET version via `learn`; defaults have changed.
- **Policy-based authorization** (`[Authorize(Policy = "...")]`) over scattered role string checks —
  policies are testable and centralized.
- **Resource-based authorization** for "is this *mine*?" — the `[Authorize]` attribute proves the
  caller is logged in, not that the row belongs to them. Check ownership explicitly (`backend`, IDOR).
- **Antiforgery tokens** for cookie-authenticated form posts; **CORS** configured explicitly for a
  separate frontend origin — never `AllowAnyOrigin` together with credentials.

## Async/await correctness
Mistakes here cause deadlocks and thread-pool starvation under load — invisible in dev, fatal in prod.
- **Async all the way down.** Never `.Result`, `.Wait()`, or `GetAwaiter().GetResult()` on async code
  in a request path — that's the classic deadlock/starvation cause.
- **`async void` only for event handlers.** Anywhere else an exception is unobservable and crashes the
  process. Use `async Task`.
- **`CancellationToken` accepted and passed through** every async call — so a cancelled request stops
  doing work instead of finishing an abandoned query.
- **`ConfigureAwait(false)` in library code** (not needed in ASP.NET Core app code, which has no
  synchronization context).
- **Parallel vs concurrent** — `Task.WhenAll` for independent I/O; don't use it on the same
  `DbContext` (see above).
- **`IAsyncEnumerable`** for streaming large result sets instead of materializing everything.

## Blazor
- **Server** — UI runs on the server over SignalR. Small download, instant start, **needs a live
  connection** and holds per-user server memory. Latency shows in every interaction. Use `IDbContextFactory`
  (the circuit is long-lived; a scoped `DbContext` would live far too long).
- **WebAssembly** — runs in the browser, works offline, larger initial download, and **all shipped
  code is public** — never put a secret or a trust decision in WASM; enforce authorization on the server.
- **Auto/hybrid render modes** exist in recent versions — which are available depends on the target
  framework; confirm via `learn`.
- **`@key` on dynamic lists**, `StateHasChanged` only when needed, and dispose subscriptions in
  `IDisposable`/`IAsyncDisposable` — leaked handlers are the common Blazor memory bug.

## MAUI, WPF, WinForms, WinUI (desktop and mobile)
Packaging, installers, and cross-OS distribution → `desktop`. Framework choice:
- **MAUI** — one codebase for Android, iOS, macOS, and Windows. Choose it when you need mobile **and**
  desktop from C#. Platform-specific code goes in `Platforms/`.
- **WPF / WinForms / WinUI** — Windows only. WPF for rich XAML desktop, WinForms for simple internal
  tools, WinUI for modern Windows styling. Not cross-platform; say so plainly if the user needs Linux
  or macOS.
- **MVVM** is the pattern for XAML UIs — the view binds to a view-model, no logic in code-behind. Use
  the community MVVM toolkit's source generators rather than hand-writing `INotifyPropertyChanged`.
- **Never block the UI thread.** Long work goes on a background task; marshal back to the UI thread to
  update bindings. A frozen window is almost always this.
- **UI/UX applies to desktop too** (`ui-ux`) — hierarchy, states, and contrast are not web-only.
- If the team already has a React web app and wants desktop, compare MAUI against Electron/Tauri
  honestly (`desktop`) — reusing the existing web skills is often the cheaper path.

## Background work
- **`IHostedService` / `BackgroundService`** for in-process background jobs. Handle the
  `CancellationToken` so shutdown is graceful, and **create a scope** to resolve scoped services
  (a `BackgroundService` is a singleton).
- **In-process background work dies with the process.** For anything that must survive a restart or
  retry reliably, use a real queue (`backend`).
- **Worker Service** project type for a standalone processor; runs as a Windows Service or a Linux
  `systemd` unit (`infra`).

## Testing
Level guidance → `testing`; auto-verify rule → `ENGINEERING.md`.
- **xUnit** is the common default (NUnit/MSTest equally valid — match the repo).
- **`WebApplicationFactory<T>`** for integration tests that exercise the real pipeline — routing,
  middleware, DI, and auth. These catch far more than unit tests of controllers.
- **Test against a real database** where it matters (Testcontainers, or a local instance). The **EF
  in-memory provider is not a relational database** — it silently permits things SQL rejects and gives
  false confidence. Use SQLite in-memory or a container instead.
- **Mock at the boundary you own** (an interface for an external service), not EF itself.
- Run `dotnet test` after changes and report the real result.

## Pairing .NET with a JS frontend
Extremely common: a .NET API plus a React/Next/Vite/RN app, in sibling folders or one solution.
- **The contract is the seam** — most FE/BE bugs are drift (a renamed field, a nullable the UI assumes
  present, a `DateTime` serialized without a timezone, a decimal arriving as a string). Generate a
  **typed client from OpenAPI** rather than hand-writing types twice (`api-tooling`).
- **JSON casing** — .NET serializes camelCase by default in ASP.NET Core; confirm it matches what the
  UI expects rather than assuming.
- **`DateTime` vs `DateTimeOffset`** — prefer `DateTimeOffset`/UTC and serialize ISO-8601. Timezone
  bugs across the seam are endemic.
- **CORS and cookies** cause "works in Postman, fails in the browser" (`infra`).
- **Deploy order** — additive backend change first, then the UI (`infra`).
- Route the frontend half to `react-web`/`nextjs`/`react-native`, the .NET half here.

## Publishing and running
- **`dotnet publish -c Release`**; framework-dependent (smaller, needs the runtime) vs
  **self-contained** (bundles the runtime, larger, no install needed).
- **Runtime identifiers** matter for self-contained and native builds — `win-x64`, `linux-x64`,
  `linux-arm64`, `osx-arm64`. **Publishing for the wrong RID is a top cross-OS failure** (`infra`).
- **Containers** — the official ASP.NET runtime image, multi-stage build, non-root user (`docker`).
- **Linux notes** — case-sensitive paths (a wrong-case `Views/` reference works on Windows and breaks
  on Linux), no Windows-only APIs (registry, WPF), and `systemd` for services (`infra`).

## Guardrails
- **Detect `<TargetFramework>` first** and advise for *that* version. Never state a .NET API or default
  from memory → `learn`, cite source + date, mark unverified `Needs-validation`.
- **Distinguish .NET Framework 4.x from modern .NET** before advising — they are different platforms.
- **Run the project's own checks after changes** — `dotnet build`, `dotnet test`, the analyzers — and
  report the real output (`ENGINEERING.md` auto-verify).
- **Ask before adding a NuGet package** or changing the target framework; both are shared-state calls.
- **Never output a connection string or secret value** — key names only (`GIT.md`).
- **Never expose EF entities from an endpoint**, and always check resource ownership, not just
  authentication.
- **Comments follow the plugin standard** — 1–2 lines, plain English, *why* not *what*. XML doc
  comments on public APIs state purpose, not the signature.
- **Right-size** — say so when Clean Architecture, MediatR, or a microservice split isn't warranted yet.
