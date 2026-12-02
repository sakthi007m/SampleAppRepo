---
name: docker
description: Containerize a frontend/mobile app — Dockerfiles for Node/Next/Vite, multi-stage builds, docker-compose for local dev + a DB, dev containers, image-size/caching. Use for "dockerize this", "write a Dockerfile", "compose for local dev", "image is huge". For K8s/Terraform/cloud infra use learn. Detects the stack first.
disable-model-invocation: false
user-invocable: false
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch
---

# Docker (containerize a frontend/mobile app) — reference

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` and `${CLAUDE_PLUGIN_ROOT}/STYLE.md`. Detect the stack
first (per `VERSIONING.md`) — a Next.js standalone build, a static Vite bundle, and a plain Node
server containerize differently. Baseline current as of 2026-07; confirm base-image tags against the
registry.

Per `${CLAUDE_PLUGIN_ROOT}/RUNTIME.md`: **`docker compose up` and `docker logs -f` are long-running —
put them in a visible VS Code terminal**, not an in-tool call whose output the developer can't scroll
back through. Say which ports the compose file publishes and print the URL. **Check the active docker
context before running anything** — a compose command against a remote context is a production
incident, not a local test.

**Scope:** this owns *containerizing the app in front of you*. For **orchestration → `kubernetes`**
(workloads, probes, resources, debugging a pod), pipeline security and scanning → `secops`, the cloud
around it → `infra`, and infra-as-code (Terraform) or a specific cloud service → `learn`. Don't sprawl
this skill into platform DevOps.

## First principles
- **Multi-stage builds** — build in a full image, copy only the artifact into a slim runtime. Keeps
  the final image small and free of build-time deps/secrets.
- **Layer caching** — order matters: copy `package.json` + lockfile and install deps *before*
  copying source, so a code change doesn't bust the dependency layer. Biggest single build-speed win.
- **`.dockerignore`** — exclude `node_modules`, `.git`, `.next`, `dist`, `.env*`, test/coverage. Cuts
  build context size and prevents leaking local files/secrets into the image.
- **Small base** — `node:22-alpine` (or `-slim`) for size; pin a version, don't use `latest`. Alpine
  = musl (rare native-module issues); use `-slim` (Debian) if a dep needs glibc.

## Web app patterns
- **Next.js** — set `output: "standalone"` in `next.config`; multi-stage: deps → build → copy
  `.next/standalone` + `.next/static` + `public` into a slim runner, run `node server.js`. Don't ship
  the whole repo. Pass build-time public env at build, runtime secrets at run (never bake secrets in).
- **Vite / CRA (static SPA)** — build to `dist/`, then serve as static files from **nginx** (or a
  tiny static server) — you don't need Node in the runtime image at all. Add an nginx config for
  SPA history fallback (`try_files … /index.html`).
- **Node/Express/BFF server** — multi-stage; `npm ci --omit=dev` in the runtime; run as a non-root
  user; `EXPOSE` the port; a `HEALTHCHECK` for orchestration.

## docker-compose for local dev
- Compose the app + its backing services (Postgres/Redis/etc.) so a teammate gets the whole stack
  with `docker compose up`. Use named volumes for DB data, a bind mount for source + a volume for
  `node_modules` (so the container's install isn't clobbered by the host mount), and `depends_on`
  with a healthcheck so the app waits for the DB.
- Keep dev and prod Dockerfiles/targets distinct (a `dev` stage with hot-reload vs. a lean prod
  target) — don't ship your dev image.

## Dev containers (VS Code)
- A `.devcontainer/devcontainer.json` gives every dev the same toolchain (Node version, extensions,
  CLIs) without local setup — pairs with `get-it-running`'s "no environment" case. Reference an image
  or a Dockerfile; add `features` for extras (e.g. the GitHub CLI).

## React Native / Expo caveat
- **iOS builds cannot run in Docker** (they need macOS + Xcode). Android builds *can* be
  containerized (SDK + JDK image) for CI, but for Expo prefer **EAS Build** (see `expo`/`ci-cd`)
  rather than hand-rolling a container. Say this plainly if asked to "dockerize" a mobile app.

## Before you advise
Detect the framework + its build output, and whether it's a static bundle (→ nginx, no Node runtime)
or a server (→ Node runtime). Confirm current base-image tags. Report a Dockerfile as `stage → why`,
flag any secret-baking or root-user risk (security is the top non-negotiable), and hand off to `learn`
the moment the question crosses into orchestration/infra.
