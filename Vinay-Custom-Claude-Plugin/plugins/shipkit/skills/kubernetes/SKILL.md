---
name: kubernetes
description: Kubernetes workloads — pods, deployments, services, ingress, config and secrets, resource requests and limits (OOMKill vs CPU throttling), probes, HPA autoscaling, disruption budgets, rolling updates and rollback, namespaces and RBAC, plus a systematic method for a pod that won't start or a service that can't be reached. Use for "deploy this to k8s", "CrashLoopBackOff", "pod won't start", "service unreachable", "OOMKilled", "write a manifest", "set up autoscaling", ImagePullBackOff. Verifies the active cluster context before anything.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, Edit, Write, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Kubernetes (orchestration — running it, and fixing it)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (OODA — observe real signals before theorizing) and
`${CLAUDE_PLUGIN_ROOT}/STYLE.md`. **`${CLAUDE_PLUGIN_ROOT}/RUNTIME.md` governs every command here** —
see the context rule below; it is the highest-consequence rule in this skill. For **version and
provider specifics** (an API version's current status, EKS/AKS/GKE behaviour, a controller's flags),
route to `learn` — the API surface deprecates on a schedule. **Method here; current facts via `learn`.**

Pairs with `docker` (the image that runs here), `infra` (networking, DNS, TLS, the cloud around the
cluster), `secops` (pipeline, scanning, access), `ci-cd` (what deploys it), and `architecture`
(whether you need this at all).

## Before anything: verify the context — this is the production-incident rule
```bash
kubectl config current-context      # WHICH CLUSTER am I about to change?
kubectl config get-contexts         # what else is configured
```
**`kubectl` is globally stateful.** A perfectly correct command runs against whatever context was last
selected — possibly days ago, possibly production, with nothing in the command itself to indicate it.
This is the single most common way people cause outages with Kubernetes.

- **Check the context before every mutating command**, and state which cluster you're targeting
  (`RUNTIME.md` — one line before anything with consequences).
- **Anything not a local cluster (kind/minikube/Docker Desktop) requires an explicit yes** — including
  `apply`, `delete`, `scale`, `rollout restart`, and `edit`.
- **Read-only commands still need a heads-up** on a shared cluster — and `kubectl exec` into a
  production pod is **not** read-only.
- Prefer `--context` explicitly on important commands rather than relying on the ambient one.
- **Never `kubectl delete` to "clean up" without reading what matches first.** A label selector that
  matches more than intended is unrecoverable.

## Do you actually need Kubernetes?
Ask before adopting (`ENGINEERING.md`: should we build this?). K8s solves real problems — many
services, elastic scaling, self-healing, per-team isolation — at the cost of a genuinely large
operational surface. A small number of services often runs better and far cheaper on a PaaS or plain
containers (`architecture`, `infra`). **Adopting it because it's expected is how a two-service startup
acquires a full-time platform problem.** If it's already in use, this skill is about operating it well.

## The model — you declare intent, controllers reconcile
Everything follows from this: **you describe the desired state; controllers work continuously to reach
it.** So "I deleted the pod and it came back" is correct behaviour — a Deployment owns it. Change the
owner, not the pod.

- **Pod** — one or more containers sharing a network namespace. Ephemeral, always replaceable.
- **Deployment** — the usual owner for stateless apps; manages ReplicaSets and rolling updates.
- **StatefulSet** — stable identity and storage per replica (databases, queues). Different scaling
  and update semantics — don't reach for it unless identity genuinely matters.
- **DaemonSet** — one per node (agents, log shippers). **Job/CronJob** — run to completion.
- **Service** — a stable virtual IP and DNS name in front of a changing set of pods.
- **Ingress / Gateway** — HTTP routing from outside into services (`infra` for DNS and TLS).
- **ConfigMap / Secret** — configuration and credentials, mounted or injected as env.

**Kubernetes `Secret`s are base64-encoded, not encrypted, by default.** Anyone who can read them in the
namespace can read the values. Enable encryption at rest and restrict RBAC, or use an external secret
store (`security`, `secops`).

## Resources — requests and limits decide your reliability
The most consequential fields in a manifest, and the most often left blank.

- **Requests** = what the scheduler reserves. Too low and pods land on a node with nothing left to give;
  too high and you pay for idle capacity.
- **Limits** = the ceiling, and the two resources behave **completely differently**:
  - **Memory over the limit → the container is killed (OOMKilled).** No warning, no graceful shutdown.
  - **CPU over the limit → throttled, not killed.** The app just gets slower, often mysteriously —
    latency spikes with no errors and normal-looking CPU graphs. **CPU limits are a frequent cause of
    unexplained latency**; consider requests without tight limits for latency-sensitive services.
- **No requests set** means best-effort QoS — first to be evicted under pressure.
- **Right-size from real usage**, not a guess — measure, then set (`ENGINEERING.md`). Revisit after
  traffic changes.
- **A JVM/Node process must be told about the limit** or it sizes its heap to the *node's* memory and
  gets OOMKilled at a fraction of what it expected.

## Probes — wrong probes cause the outages they're meant to prevent
- **Liveness** — "is it wedged?" Failure **restarts** the container. Make it cheap and dependency-free.
  **A liveness probe that checks the database restarts every pod when the database blips**, turning a
  degraded dependency into a total outage with a restart storm.
- **Readiness** — "can it take traffic *right now*?" Failure removes it from the Service. This is where
  dependency checks belong. It must flip to not-ready on shutdown *before* the server stops accepting
  (`node`, and `RUNTIME.md`'s graceful-shutdown point).
- **Startup** — for slow starters, so liveness doesn't kill a container that's merely still booting.
  A slow-starting app with no startup probe and a short liveness delay never becomes ready — it just
  restarts forever.
- Get these wrong and the symptom is a healthy-looking app that's constantly restarting or silently
  receiving no traffic.

## Debugging — a fixed order, symptom first
Follow it; don't jump to a favourite theory (`ENGINEERING.md`).

```bash
kubectl get pods                          # STATUS is the first clue
kubectl describe pod <name>               # Events at the bottom — read these FIRST
kubectl logs <name>                       # current container
kubectl logs <name> --previous            # the one that just died — where the real error is
kubectl get events --sort-by=.lastTimestamp
```

**`describe`'s Events section answers most of these outright.** Read it before theorizing.

| STATUS | Almost always means |
|---|---|
| `Pending` | Nothing can schedule it — insufficient CPU/memory on any node, an unbound PVC, or a taint/affinity rule. `describe` says which. |
| `ImagePullBackOff` | Wrong image name/tag, or missing registry credentials. |
| `CrashLoopBackOff` | It starts and exits repeatedly. **`logs --previous` has the actual error** — usually missing config, a failed dependency at boot, or an immediate crash. |
| `OOMKilled` (in describe) | Exceeded the memory limit. Raise the limit **or** fix the leak — decide which, don't reflexively raise. |
| `Running` but not `Ready` | The readiness probe is failing. The app may be fine and the probe wrong. |
| `Terminating` (stuck) | A finalizer, or a process ignoring SIGTERM until the grace period expires. |

**Service unreachable** — check in this order, because each step depends on the previous:
1. **Do the Service's selector labels actually match the pod's labels?** A typo here is the most common
   cause, and everything looks healthy. `kubectl get endpoints <svc>` — **empty endpoints proves it**.
2. Is the pod **Ready**? Not-ready pods are deliberately excluded.
3. `targetPort` vs the port the container actually listens on — and is it bound to `0.0.0.0`, not
   `127.0.0.1`? A container listening on localhost is unreachable from outside the pod.
4. DNS from inside the cluster, then NetworkPolicy (a default-deny policy blocks traffic silently).
5. Only then Ingress, TLS, and the load balancer (`infra`).

**`kubectl port-forward` reaches a pod directly, bypassing Service and Ingress** — the fastest way to
split "the app is broken" from "the routing is broken". Per `RUNTIME.md` it's long-running: **visible
terminal**, and print the local URL.

## Rollouts & rollback
- **Rolling update by default** — `maxUnavailable`/`maxSurge` control the pace. `kubectl rollout status`
  waits and reports; use it in CI so a failed deploy fails the pipeline (`ci-cd`).
- **`kubectl rollout undo` is the fast rollback** — but it reverts the *workload*, not database
  migrations or config elsewhere. A rollback plan must be tested end-to-end (`release-strategy`).
- **PodDisruptionBudget** keeps voluntary disruptions (node drains, upgrades) from taking all replicas
  at once. Without one, a routine node upgrade can cause an outage.
- **Deployments must be reproducible from version control** — cluster state drifting from the repo is
  how nobody can explain what's running. Manifests/Helm/Kustomize in git (`ci-cd`).

## Scaling
- **HPA scales replicas on a metric** — it can only help if the app scales horizontally and requests
  are set sensibly (HPA on CPU is meaningless without a CPU request).
- **Scaling out doesn't fix a bottleneck downstream** — more replicas against one exhausted database
  connection pool makes it worse (`database`). Find the actual limit first.
- **Cluster autoscaling adds nodes**, which takes minutes — not a response to a traffic spike measured
  in seconds. Keep headroom.

## Namespaces, RBAC, and multi-team clusters
- **Namespaces for isolation**, with ResourceQuota and LimitRange so one team can't starve the cluster.
- **RBAC least privilege** — few humans need cluster-admin; workloads get a dedicated ServiceAccount
  with only what they need (`secops`).
- **The default ServiceAccount token is mounted into pods unless disabled** — an app compromise
  becomes cluster access. Disable it where unused.
- **NetworkPolicy is default-allow until a policy exists** — most clusters permit any pod to reach any
  other. Restrict namespace-to-namespace deliberately (`security`).

## Guardrails
- **Verify the context before every command; non-local requires an explicit yes** (`RUNTIME.md`).
  State the target cluster in one line.
- **`describe` and `logs --previous` before theorizing** — the answer is usually already there.
- **Long-running commands (`port-forward`, `logs -f`, `rollout status`) go in a visible terminal**
  (`RUNTIME.md`); print the local URL.
- **Never assert an API version's status or a provider's behaviour from memory** → `learn`; the API
  deprecates on a schedule and manifests silently rot (`VERSIONING.md`).
- **Never `kubectl delete` by selector without listing matches first**; never `exec` into production
  without saying so.
- **Kubernetes Secrets are not encrypted by default** — never treat them as safe storage, and never
  print their values (`GIT.md`).
- **Don't raise a memory limit reflexively on OOMKill** — decide whether it's a leak first (`node`).
- Cluster-level and tenancy decisions are **ADR-worthy** (`architecture`).
