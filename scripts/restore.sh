#!/usr/bin/env bash
# Usage: scripts/restore.sh [--yes] <backup-file>
# DB_PROVIDER (env or .env): Postgres (default, .dump) | SqlServer (.bak)
# Overwrites existing data. Asks you to type the database name unless --yes or FORCE=1.
set -euo pipefail

assume_yes=false
if [ "${FORCE:-}" = "1" ]; then assume_yes=true; fi
args=()
for arg in "$@"; do
  case "$arg" in
    --yes|-y) assume_yes=true ;;
    *) args+=("$arg") ;;
  esac
done

if [ "${#args[@]}" -ne 1 ]; then
  echo "Usage: $0 [--yes] <backup-file>" >&2
  exit 2
fi

cd "$(dirname "$0")/.."
file="${args[0]}"

read_env_file_value() {
  [ -f .env ] || return 0
  grep -E "^$1=" .env | tail -n 1 | cut -d= -f2- | tr -d '\r' || true
}
DB_PROVIDER="${DB_PROVIDER:-$(read_env_file_value DB_PROVIDER)}"
DB_PROVIDER="${DB_PROVIDER:-Postgres}"
MSSQL_DB="${MSSQL_DB:-$(read_env_file_value MSSQL_DB)}"
MSSQL_DB="${MSSQL_DB:-peoplehub}"
POSTGRES_DB="${POSTGRES_DB:-$(read_env_file_value POSTGRES_DB)}"
POSTGRES_DB="${POSTGRES_DB:-peoplehub}"

case "$DB_PROVIDER" in
  Postgres) compose=(docker compose --profile postgres); expected_ext=".dump"; db_name="$POSTGRES_DB" ;;
  SqlServer) compose=(docker compose --profile sqlserver); expected_ext=".bak"; db_name="$MSSQL_DB" ;;
  *) echo "Unsupported DB_PROVIDER '$DB_PROVIDER' (expected Postgres or SqlServer)" >&2; exit 2 ;;
esac

case "$file" in
  *"$expected_ext") ;;
  *) echo "Wrong file type for $DB_PROVIDER: expected a $expected_ext file, got $file" >&2; exit 2 ;;
esac
if [ ! -f "$file" ]; then
  echo "Backup file not found: $file" >&2
  exit 1
fi
if [ "$DB_PROVIDER" = "SqlServer" ] && ! [[ "$MSSQL_DB" =~ ^[A-Za-z0-9_]+$ ]]; then
  echo "MSSQL_DB must contain only letters, digits and underscores: $MSSQL_DB" >&2
  exit 2
fi

if [ "$assume_yes" != true ]; then
  echo "This will OVERWRITE the current $DB_PROVIDER database '$db_name' with $file."
  read -r -p "Type the database name ($db_name) to continue: " answer
  if [ "$answer" != "$db_name" ]; then
    echo "Restore aborted." >&2
    exit 1
  fi
fi

restore_postgres() {
  # existing objects are dropped (--clean --if-exists)
  "${compose[@]}" exec -T postgres sh -c \
    'pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists --no-owner' < "$file"
}

restore_sqlserver() {
  remote="/var/opt/mssql/backup/restore-$$.bak"
  "${compose[@]}" cp "$file" "sqlserver:$remote"
  # Copied files are root-owned; make readable by the mssql user, and always clean up.
  "${compose[@]}" exec -T -u 0 sqlserver chmod 644 "$remote"
  # shellcheck disable=SC2064  # expand $remote now; the function's scope ends before EXIT
  trap "docker compose --profile sqlserver exec -T -u 0 sqlserver rm -f '$remote' >/dev/null 2>&1 || true" EXIT

  # Password comes from the container's own MSSQL_SA_PASSWORD, never from the command line.
  "${compose[@]}" exec -T sqlserver sh -c '
    export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
    exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -v DB="$1" FILE="$2" -i /dev/stdin
  ' sh "$MSSQL_DB" "$remote" <<'SQL'
:on error exit
DECLARE @db sysname = N'$(DB)';
DECLARE @file nvarchar(4000) = N'$(FILE)';
DECLARE @sql nvarchar(max);
SET @sql = N'RESTORE VERIFYONLY FROM DISK = ' + QUOTENAME(@file, CHAR(39)) + N' WITH CHECKSUM';
EXEC sys.sp_executesql @sql;
IF DB_ID(@db) IS NOT NULL
BEGIN
  SET @sql = N'ALTER DATABASE ' + QUOTENAME(@db) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE';
  EXEC sys.sp_executesql @sql;
END;
BEGIN TRY
  SET @sql = N'RESTORE DATABASE ' + QUOTENAME(@db) + N' FROM DISK = ' + QUOTENAME(@file, CHAR(39)) + N' WITH REPLACE, CHECKSUM';
  EXEC sys.sp_executesql @sql;
END TRY
BEGIN CATCH
  IF DB_ID(@db) IS NOT NULL
  BEGIN
    SET @sql = N'ALTER DATABASE ' + QUOTENAME(@db) + N' SET MULTI_USER';
    EXEC sys.sp_executesql @sql;
  END;
  THROW;
END CATCH;
SET @sql = N'ALTER DATABASE ' + QUOTENAME(@db) + N' SET MULTI_USER';
EXEC sys.sp_executesql @sql;
SQL
}

case "$DB_PROVIDER" in
  Postgres) restore_postgres ;;
  SqlServer) restore_sqlserver ;;
esac
echo "Restore completed from $file"
