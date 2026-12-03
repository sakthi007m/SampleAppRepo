# Deployment and recovery

Setup steps (compose, `.env`, backup and restore commands, WAL/PITR summary) are in
the root [README](../README.md). This page covers running the stack, CI, and the
policies around them.

## Run everything locally

SQL Server is the only supported database. `docker compose up --build -d` starts
`sqlserver-init`, `sqlserver`, `api` and `web`.

```bash
cp .env.example .env            # then replace the placeholder passwords and Auth__JwtKey
docker compose up --build -d
```

| What | URL |
| --- | --- |
| Web app | `http://localhost:3000` (`WEB_PORT`) |
| Swagger | `http://localhost:8080/swagger` (`API_PORT`) |
| Health | `http://localhost:8080/health`, `/health/live`, `/health/ready` |

First run on an empty database: set `APPLY_MIGRATIONS=true` once, start the stack,
then set it back to `false`. Set `Seed__Enabled=true` once if you want demo data (the
seeder is idempotent). `docker compose ps` shows health for `api-*`, `web` and the
database.

The `web` service builds from `web/Dockerfile`, which must be a multi-stage Next.js
`output: "standalone"` build that honours the `API_BASE_URL` build argument. If that
file is missing, `docker compose build web` and the CI `docker build check` job fail
until it exists.

### Without Docker for the app

```bash
ConnectionStrings__PeopleHub='<connection string>' APPLY_MIGRATIONS=true \
  dotnet run --project src/PeopleHub.Api            # http://localhost:8080 with ASPNETCORE_URLS
cd web && npm ci && API_BASE_URL=http://localhost:8080 npm run dev   # http://localhost:3000
```

The compose sqlserver service does not publish its port; point the connection string at
your own database, or add a port mapping in a local override file.

### In a GitHub Codespace

Ports 3000 (web) and 8080 (API) must be forwarded. Set their visibility to **Public**
in the Ports tab if you want to open them outside your own browser session
(`gh codespace ports visibility 3000:public 8080:public`). Then:

- Web: the forwarded URL for 3000. The browser calls `/api/*` on that same origin, so
  no CORS setting is needed.
- Swagger: the forwarded URL for 8080 plus `/swagger`.
- If a browser calls the API origin directly, set `Cors__AllowedOrigins` to the forwarded
  web URL.
- Public ports are reachable by anyone with the URL. With `Auth__Enabled=false` that
  means anyone can read and change data. Turn auth on, or keep the ports private.

## Continuous integration

`.github/workflows/ci.yml` runs on pushes to `main` and on pull requests:

| Job | What it checks |
| --- | --- |
| `test` | Build in Release, run `dotnet test`, then fail on vulnerable packages. |
| `migration drift` | `dotnet ef migrations has-pending-model-changes`. Fails when the model changed without a migration. |
| `web (lint, build)` | Node 22: `npm ci`, `npm run lint`, `npm run build` in `web/`. |
| `docker build check` | Builds the API and web images and runs `docker compose config`. |

Run the drift check locally (no database connection is made; the connection string only
has to be well formed):

```bash
export DOTNET_ROLL_FORWARD=Major   # only when the machine lacks a .NET 8 runtime
PEOPLEHUB_CONNECTION='Server=localhost;Database=x;User Id=x;Password=x;TrustServerCertificate=True' \
  dotnet ef migrations has-pending-model-changes --project src/PeopleHub.Data.Migrations.SqlServer
```

Prints "No changes have been made to the model since the last migration." when clean
(checked 2026-12-03 with dotnet-ef 9.0.9).

## Migrations

### Policy

- The API never migrates by itself. It only runs `Database.Migrate()` when the
  environment variable `APPLY_MIGRATIONS` is `true` (checked in `Program.cs`).
  Compose defaults it to `false`.
- Apply a migration as a deliberate one-off step, then set the variable back to
  `false`. Do not leave it on.
- Take a backup first (see [Backup and restore](#backup-and-restore)).
- Read the SQL before you apply it. Do not apply migrations that you have not
  read to production.
- Prefer additive changes (new table, new nullable column). Do the destructive step
  (drop, rename) in a later release, after no running code uses the old shape.
  The spec forbids automatic destructive production migrations.

### Add a migration

`dotnet-ef` must be installed (`dotnet tool install --global dotnet-ef`).

```bash
export PEOPLEHUB_CONNECTION='<SQL Server connection string>'
dotnet ef migrations add <Name> --project src/PeopleHub.Data.Migrations.SqlServer
```

The design-time factory in that project reads `PEOPLEHUB_CONNECTION`. If the
variable is empty it throws and tells you to set it.

The test `Migrations_HaveNoPendingModelChanges` fails if you change the model and
forget the migration.

### See the SQL before applying

```bash
export PEOPLEHUB_CONNECTION='<connection string>'   # not contacted for this command
dotnet ef migrations script --idempotent --project src/PeopleHub.Data.Migrations.SqlServer
```

Success: SQL text on stdout checking `__EFMigrationsHistory` first. The `--idempotent`
script checks the history table and skips migrations already applied, so it is safe
to run on any version of the database. It does not need a live database.

If `dotnet ef` fails with a missing .NET 8 runtime, set `DOTNET_ROLL_FORWARD=Major`
(see [testing.md](testing.md#only-newer-net-runtimes-installed)).

### Apply

Either use `APPLY_MIGRATIONS=true` as in the README, or run the script above with
`sqlcmd` using the migrator login from [Least-privilege database roles](#least-privilege-database-roles).
With the role split, use the second route: the API's own login should not have
rights to change the schema.

## Rollback strategy

EF migrations have a `Down` method, but treat it as a last resort. The
`InitialCreate` `Down` drops tables, and a `Down` for a later migration can lose
data written since.

Order of preference:

1. **Roll forward.** Fix the problem with a new migration. Safest, because it keeps data.
2. **Restore the pre-migration backup.** Always possible if you took one. Loses
   everything written after the backup. For recovery to a moment just before the
   bad change, use point-in-time recovery ([below](#wal-archiving-and-point-in-time-recovery)).
3. **Revert to an earlier migration** with `dotnet ef database update <PreviousMigrationName>`.
   Only after reading the `Down` code and confirming it does not drop data you need.

Keep the application version and the schema compatible in both directions for one
release. That means: the new code works on the old schema, or the schema change is
additive, so rolling the API image back does not need a schema rollback.

## Backup and restore

Commands are in the README. Policy:

- Take a backup before every migration and before any manual data fix.
- Store backups off the host, encrypted, with access limited to the people who may
  read employee and payroll data. Dump files contain all of it.
- Test a restore on a scratch environment on a schedule. A backup that has never been
  restored is not known to work.
- `scripts/restore.sh` **overwrites** the target database and asks you to type the
  database name (`MSSQL_DB`). `--yes` or `FORCE=1` skips the prompt. Do not use those
  in production.
- `scripts/backup.sh` deletes `backups/peoplehub-*.bak` files older than
  `BACKUP_RETENTION_DAYS` (default 14, `0` disables) after a successful backup.
  It only touches regular files directly in `backups/` that match that name pattern.
  Backups on the same host are not a disaster-recovery copy; copy them off the host.
- The scripts work on the Compose `sqlserver` service. They do not back up a managed
  or remote database; use that service's own backup feature.

## Transaction log backups and point-in-time recovery

A full `BACKUP DATABASE` restores only to the moment it was taken. SQL Server
point-in-time recovery needs the database in the `FULL` recovery model plus
transaction log backups taken on a schedule between full backups:

- Prefer a managed SQL Server service (Azure SQL, RDS for SQL Server) that offers
  point-in-time restore out of the box. It removes most of the work.
- If you run it yourself: `ALTER DATABASE peoplehub SET RECOVERY FULL;`, take a full
  backup, then schedule `BACKUP LOG peoplehub TO DISK = ...` on an interval (e.g. every
  15 minutes).
- Recover with `RESTORE DATABASE ... WITH NORECOVERY` from the full backup, then
  `RESTORE LOG ... WITH STOPAT = '<time before the bad change>', RECOVERY`.
- Practice a point-in-time restore before you need one. Not tested in this repo.

## Least-privilege database roles

The Compose file connects as `sa`, which owns the database. Do not run the API as
`sa` in production. Use two logins:

| Login | Used by | Can do |
| --- | --- | --- |
| `peoplehub_migrator` | the migration step only | `db_ddladmin` + `db_datawriter` on `peoplehub`. Can change schema. |
| `peoplehub_app` | the running API | `db_datareader` + `db_datawriter` on `peoplehub`. No schema changes. |

Run this as `sa` (or another sysadmin), connected to the `peoplehub` database:

```sql
CREATE LOGIN peoplehub_migrator WITH PASSWORD = '<strong password>';
CREATE LOGIN peoplehub_app WITH PASSWORD = '<strong password>';

USE peoplehub;
CREATE USER peoplehub_migrator FOR LOGIN peoplehub_migrator;
CREATE USER peoplehub_app FOR LOGIN peoplehub_app;

ALTER ROLE db_ddladmin ADD MEMBER peoplehub_migrator;
ALTER ROLE db_datawriter ADD MEMBER peoplehub_migrator;
ALTER ROLE db_datareader ADD MEMBER peoplehub_app;
ALTER ROLE db_datawriter ADD MEMBER peoplehub_app;
```

Then:

1. Run the migrations with a connection string using `peoplehub_migrator`.
2. Make the audit log append-only for the app, after the migration created the table:

   ```sql
   DENY UPDATE, DELETE ON audit_logs TO peoplehub_app;
   ```

3. Point `ConnectionStrings__PeopleHub` at `peoplehub_app`.

Keys are `uniqueidentifier` values made by the application, so there are no
identity/sequence grants to worry about.

Because the role split means the API cannot change the schema, `APPLY_MIGRATIONS=true`
only works with the migrator's connection string. Do not use the app login for it.

## TLS

- **Browser/client to API:** the API listens on plain HTTP (`ASPNETCORE_URLS=http://+:8080`
  in the Dockerfile). There is no HTTPS or HSTS configuration in the code. Put a
  reverse proxy or load balancer in front that terminates TLS. Not set up in this repo.
- **API to SQL Server:** the `api` service in `docker-compose.yml` uses `Encrypt=True` with
  `TrustServerCertificate=True`. That encrypts the link but accepts any certificate.
  It is for development only. In production use a certificate the API trusts and drop
  `TrustServerCertificate`.
- **Do not publish the database port** in production. The compose file does not
  publish database ports; only the API (`API_PORT`) and web (`WEB_PORT`) ports are
  published.
- **Secrets:** keep `Auth__JwtKey` and passwords in `.env` (git-ignored) or a secret
  store. Do not run production with `Auth__Enabled=false`.
- **Backups** are not encrypted by the scripts. Encrypt them where you store them.
