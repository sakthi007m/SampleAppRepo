---
name: database
description: Design, query, and operate the data layer — relational (Postgres/MySQL/SQL Server) and NoSQL (Mongo/DynamoDB/Redis/Cassandra/search). Carries the durable method (model the data, index for the real query, migrate without downtime, pool connections, find the slow query with EXPLAIN, pick SQL vs NoSQL from the access pattern) and fetches engine-specific syntax and current limits via learn. Use for "design this schema", "this query is slow", "add an index", "write a migration", "SQL or NoSQL", "we're deadlocking", "connection pool exhausted", "N+1 queries". Detects the installed engine and ORM first.
disable-model-invocation: false
user-invocable: true
allowed-tools: Read, Grep, Glob, Bash, WebFetch, WebSearch, Skill, AskUserQuestion
---

# Database (design & operate the data layer)

Follow `${CLAUDE_PLUGIN_ROOT}/ENGINEERING.md` (first-principles, root-cause, blast radius) and
`${CLAUDE_PLUGIN_ROOT}/STYLE.md` (terse, plain English, signal confidence). This skill carries the
**durable method** — how to model, index, migrate, and diagnose. For **engine-specific syntax,
current limits, and pricing** (Postgres 17 features, DynamoDB partition limits, Mongo's current
aggregation operators), route to `learn` — never assert them from memory. **Method here; current
facts via `learn`.** Pairs with `architecture` (where the DB sits in the system) and `backend`
(how the app talks to it).

## Step 0 — Detect what they actually run (never advise blind)
Per `${CLAUDE_PLUGIN_ROOT}/VERSIONING.md`, the installed engine wins over any baseline. Detect first,
silently, and state what you found in one line:

| What | Where it actually lives |
|---|---|
| Engine + version | `docker-compose.yml` image tag · `SELECT version()` · `.env.example` keys (`DATABASE_URL` — the **name**, never the value) · a managed-DB dashboard reference |
| ORM / query layer | `package.json` (prisma, drizzle, typeorm, sequelize, knex, mongoose) · `requirements.txt` (sqlalchemy, django) · `go.mod` (gorm, sqlc) · `pom.xml` (hibernate) |
| Schema | `prisma/schema.prisma` · `migrations/` · `*.sql` · Django `models.py` · entity classes |
| Migration tool | `prisma migrate` · `drizzle-kit` · `flyway`/`liquibase` · `alembic` · `knex migrations` · Rails/Django built-ins |
| Real shape | Row counts, index list, and the slow-query log — **ask before running anything against a live DB** |

**Access is read-only by default.** Reading schema, running `EXPLAIN`, and `SELECT`ing are fine on a
dev DB. **Writes, `ALTER`, migrations, and anything against production need explicit go-ahead** — say
what you'd run and wait. Never read secret values out of a connection string (`GIT.md`); the key name
is enough.

## Choosing the store — from the access pattern, not the trend
Pick by **how the data is read and written**, not by what's fashionable. Most apps should start with
**one Postgres** and add a second store only when a measured need appears.

| Need | Reach for | Why |
|---|---|---|
| Related entities, transactions, ad-hoc queries, reporting | **Relational (Postgres default)** | ACID, joins, constraints, mature tooling. Handles JSON too (`jsonb`) — you rarely need a document DB *as well*. |
| Single-key lookups at extreme scale, predictable access | **Key-value / wide-column** (DynamoDB, Cassandra) | Predictable latency at scale — but you must design the key for the query up front; ad-hoc queries are painful. |
| Documents with varying shape, no cross-entity transactions | **Document** (Mongo) | Flexible shape. Weigh against Postgres `jsonb` first — it usually wins for mixed workloads. |
| Hot reads, sessions, rate limits, ephemeral state | **Cache / in-memory** (Redis) | Sub-ms reads. **Cache, not source of truth** — assume it can vanish. |
| Full-text / faceted / fuzzy search | **Search index** (Elastic/OpenSearch, Postgres FTS, Meilisearch) | Ranking + analyzers. Postgres FTS is enough for a lot of apps — try it before adding a cluster. |
| Time-series, metrics, events | **Time-series** (Timescale, Influx, ClickHouse) | Compression + time-bucketed queries at volume. |

> **The honest default:** Postgres until a measured limit says otherwise. "SQL vs NoSQL" is usually
> answered by "do we need joins and transactions?" — if yes, relational; the scale story is a rung on
> `architecture`'s scaling ladder, not a reason to start on NoSQL.

## Modeling — get this right; it's the expensive thing to change
1. **Model the entities and their real relationships** (1-1, 1-N, N-N) before any table exists.
2. **Normalize first** (3NF as the default), then **denormalize deliberately** where a measured read
   pattern demands it — and say what you're trading (write amplification, staleness).
3. **Constraints are cheap correctness.** `NOT NULL`, `UNIQUE`, `CHECK`, and **foreign keys** stop
   bad data at the door. An app-layer check is not a substitute — concurrent writers bypass it.
4. **Pick key types deliberately.** Auto-increment `bigint` (compact, ordered, but enumerable and
   awkward across shards) vs **UUIDv7 / ULID** (unordered-safe, distributed-friendly, time-sortable —
   prefer over UUIDv4, which fragments B-tree indexes).
5. **Types matter.** Money → `decimal`/`numeric`, **never** float. Timestamps → `timestamptz` stored
   in UTC. Enums → a constrained column or lookup table, not free text.
6. **Soft delete vs hard delete** — decide once, per table, and be consistent. Soft delete means every
   query needs the filter; enforce it at the data layer, not per-query.
7. **Multi-tenancy** — if the app is multi-tenant, the `tenant_id` filter must be enforced at the data
   layer (row-level security, a scoped repository, or a query builder that can't omit it). A missing
   filter is a data-leak bug, not a display bug. See `architecture` for the isolation models.
8. **Audit columns** — `created_at`, `updated_at`, and who changed it, if the domain needs a trail.
   Regulated domains → `compliance` for real audit logging.

## Indexing — for the query you actually run
An index is a **write cost paid for a read win**. Add them on evidence, not on instinct.

- **Index what you filter, join, and sort on** — the `WHERE`, `JOIN`, and `ORDER BY` columns.
- **Composite index order is the whole game** — leftmost-prefix rule. An index on `(tenant_id, status,
  created_at)` serves `WHERE tenant_id=? AND status=?` and `WHERE tenant_id=?`, but **not**
  `WHERE status=?` alone. Order columns: equality first, then range/sort.
- **Covering indexes** (`INCLUDE` the selected columns) let the DB answer from the index alone.
- **Partial indexes** (`WHERE deleted_at IS NULL`) are smaller and faster for a filtered hot path.
- **A foreign key is not automatically indexed** in every engine — Postgres does *not* index the
  referencing side. Unindexed FKs make deletes and joins crawl.
- **Costs:** every index slows writes, consumes storage, and can be *unused*. Find dead indexes and
  drop them — an unused index is pure write tax.
- **Don't index low-cardinality columns alone** (a boolean); combine or use a partial index.

## Diagnosing a slow query — measure, don't guess
Root-cause per `ENGINEERING.md`; never "add an index and hope."

1. **Find the actual slow query** — the slow-query log, `pg_stat_statements`, the APM trace, or the
   ORM's query log. Optimizing the wrong query is wasted work.
2. **`EXPLAIN ANALYZE` it** (engine syntax via `learn`). Read for: **sequential scan** on a big table,
   a **nested loop** over many rows, a **sort** that spills to disk, and — critically — **estimated
   vs actual rows**. A wild mismatch means stale statistics, not a missing index.
3. **Name the actual cause** before fixing. Common ones:
   - **N+1 queries** — the loop issuing one query per row. The fix is batching/eager-loading in the
     app (`backend`), not a DB change. Most common "slow DB" that isn't the DB.
   - **Missing/wrong index** — seq scan on a filtered column, or a composite in the wrong order.
   - **`SELECT *` over wide rows / no `LIMIT`** — pulling data you discard.
   - **Function on an indexed column** (`WHERE lower(email)=?`) defeats the index → use an
     expression index or store normalized.
   - **Offset pagination deep in a large set** (`OFFSET 50000`) → **keyset/cursor pagination**.
   - **Stale statistics / bloat** → analyze/vacuum (engine-specific → `learn`).
4. **Change one thing, re-measure**, and report before→after with the real numbers.

## Transactions, locking, and concurrency
- **Keep transactions short.** A transaction held open across a network call or user think-time is
  how you get lock pile-ups and pool exhaustion.
- **Know your isolation level** and what it actually prevents (dirty/non-repeatable reads, phantoms).
  Default is usually Read Committed; `SELECT ... FOR UPDATE` or Serializable when you need more.
  Engine semantics differ meaningfully → confirm via `learn`.
- **Deadlocks** come from two transactions taking the same locks in **different orders**. Fix by
  making lock acquisition order consistent, and retry on the deadlock error — it's expected, not
  exceptional.
- **Lost updates** — read-modify-write without protection. Use optimistic concurrency (a `version`
  column) or `SELECT ... FOR UPDATE`.
- **Idempotency** for anything money-shaped or retried — a unique idempotency key, so a retried
  request can't double-charge. See `compliance` for reconciliation.

## Migrations — never break the running app
The app and the schema deploy at different moments. **Assume old and new code run simultaneously.**

- **Expand → migrate → contract** for any breaking change:
  1. *Expand* — add the new column/table, nullable, with a default. Deploy. Old code ignores it.
  2. *Migrate* — backfill in **batches** (not one giant `UPDATE` that locks the table), dual-write
     from the app.
  3. *Contract* — once all code uses the new shape, drop the old column. A separate, later deploy.
- **Never rename or drop in one step** while old code is live — that's an instant outage.
- **Adding a `NOT NULL` column with a default can rewrite the whole table** on some engines/versions.
  Check the specific engine+version behaviour via `learn` before running it on a big table.
- **Index creation locks writes** unless built concurrently (`CREATE INDEX CONCURRENTLY` in Postgres).
- **Every migration needs a tested rollback** — or an explicit "forward-only, here's the recovery
  plan." Untested rollbacks are not rollbacks.
- **Migrations belong in version control**, run by the tool the repo already uses, in CI/CD (`ci-cd`).
- **Backfills on large tables** — batch, throttle, make resumable, and log progress.

## Connections & pooling — the classic production surprise
- **Every connection costs the DB memory.** Postgres in particular handles far fewer concurrent
  connections than people assume — the limit is real and low. Confirm the number for their
  engine/instance via `learn`.
- **Serverless/edge functions multiply connections** — each instance opens its own. This is the
  single most common way a serverless app kills its database. Use a **pooler** (PgBouncer, RDS Proxy,
  the provider's serverless driver) in transaction mode.
- **Size the pool** — more connections is not more throughput; past the DB's capacity it's worse.
  Start small, measure, and watch pool-wait time.
- **Set timeouts** — connection, statement, and idle-in-transaction. An unbounded query is an outage.
- **Symptoms of pool exhaustion:** requests hang then time out, DB CPU is *low*, pool-wait climbs.
  Usually caused by long transactions or a leaked connection, not by needing a bigger pool.

## Reliability — backups, replicas, and the boring things that save you
- **A backup you haven't restored is a hope, not a backup.** Test the restore; know the RTO/RPO.
- **Point-in-time recovery** for anything you can't reconstruct.
- **Read replicas** scale reads and carry **replication lag** — a read-after-write on a replica can
  return stale data. Route reads that must be fresh to the primary.
- **Monitor:** slow queries, connection count, replication lag, cache-hit ratio, disk headroom, dead
  tuples/bloat, and failed backup jobs.

## Guardrails
- **Detect the engine, ORM, and version first.** Syntax and limits differ; advising Postgres behaviour
  to a MySQL project is the failure this avoids.
- **Never assert an engine limit, price, or feature from memory** → `learn`, cite the source + date,
  mark unverified claims `Needs-validation`.
- **Read-only by default.** Writes, `ALTER`, migrations, and production access need explicit approval,
  with the exact statement shown first.
- **Never output a connection-string value or credential** — key names only (`GIT.md`).
- **Fix the cause, not the symptom.** N+1 is an app fix; bloat is an ops fix; a missing index is a
  schema fix. Say which one it is.
- **Show before→after numbers** for any performance claim. No "this should be faster."
- Non-trivial schema/perf work → a work-log entry in `investigations/` (`STYLE.md`), and a consequential
  store choice → an ADR via `architecture`.
