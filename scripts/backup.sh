#!/usr/bin/env bash
# Usage: scripts/backup.sh [output-file]
# BACKUP DATABASE (.bak, compressed, checksummed) from the compose sqlserver service.
# BACKUP_RETENTION_DAYS (env or .env, default 14; 0 disables): after a successful backup, delete
#   backups/peoplehub-*.bak files older than that many days.
set -euo pipefail

cd "$(dirname "$0")/.."

# Read MSSQL_DB / BACKUP_RETENTION_DAYS from .env only if not already set in the environment.
read_env_file_value() {
  [ -f .env ] || return 0
  grep -E "^$1=" .env | tail -n 1 | cut -d= -f2- | tr -d '\r' || true
}
MSSQL_DB="${MSSQL_DB:-$(read_env_file_value MSSQL_DB)}"
MSSQL_DB="${MSSQL_DB:-peoplehub}"
BACKUP_RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-$(read_env_file_value BACKUP_RETENTION_DAYS)}"
BACKUP_RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-14}"
if ! [[ "$BACKUP_RETENTION_DAYS" =~ ^[0-9]+$ ]]; then
  echo "BACKUP_RETENTION_DAYS must be a non-negative integer: $BACKUP_RETENTION_DAYS" >&2
  exit 2
fi

compose=(docker compose)

mkdir -p backups
stamp="$(date -u +%Y%m%dT%H%M%SZ)"

backup_sqlserver() {
  local out="${1:-backups/peoplehub-$stamp.bak}"
  case "$out" in
    *.bak) ;;
    *) echo "SQL Server backups must use a .bak extension: $out" >&2; exit 2 ;;
  esac
  if ! [[ "$MSSQL_DB" =~ ^[A-Za-z0-9_]+$ ]]; then
    echo "MSSQL_DB must contain only letters, digits and underscores: $MSSQL_DB" >&2
    exit 2
  fi

  local remote="/var/opt/mssql/backup/peoplehub-$stamp.bak"
  # Password comes from the container's own MSSQL_SA_PASSWORD, never from the command line.
  "${compose[@]}" exec -T sqlserver sh -c '
    export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
    exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -v DB="$1" FILE="$2" -i /dev/stdin
  ' sh "$MSSQL_DB" "$remote" <<'SQL'
DECLARE @sql nvarchar(max) =
    N'BACKUP DATABASE ' + QUOTENAME(N'$(DB)')
  + N' TO DISK = ' + QUOTENAME(N'$(FILE)', CHAR(39))
  + N' WITH INIT, COMPRESSION, CHECKSUM, FORMAT';
EXEC sys.sp_executesql @sql;
SQL

  "${compose[@]}" cp "sqlserver:$remote" "$out"
  "${compose[@]}" exec -T sqlserver rm -f "$remote"

  if [ ! -s "$out" ]; then
    echo "Backup failed: $out is empty" >&2
    rm -f "$out"
    exit 1
  fi
  echo "Backup written to $out"
}

# Only regular files directly inside backups/ that match our own naming are ever removed.
prune_old_backups() {
  if [ "$BACKUP_RETENTION_DAYS" -eq 0 ]; then
    return 0
  fi
  find backups -maxdepth 1 -type f -name 'peoplehub-*.bak' \
    -mtime "+$BACKUP_RETENTION_DAYS" -print -delete | sed 's/^/Pruned old backup: /'
}

backup_sqlserver "$@"
prune_old_backups
