#!/usr/bin/env bash
set -euo pipefail
BACKUP_FILE="${1:?backup file required}"
CONN="${CONNECTIONSTRINGS__DEFAULTCONNECTION:?CONNECTIONSTRINGS__DEFAULTCONNECTION required}"
TEMP_DB="jobagent_verify_$(date +%s)"

command -v pg_restore >/dev/null
command -v psql >/dev/null
test -f "$BACKUP_FILE"

psql "$CONN" -v ON_ERROR_STOP=1 -c "CREATE DATABASE \"$TEMP_DB\";"
cleanup() { psql "$CONN" -v ON_ERROR_STOP=1 -c "DROP DATABASE IF EXISTS \"$TEMP_DB\";" || true; }
trap cleanup EXIT

TEMP_CONN=$(python - <<PY
import os,re
c=os.environ["CONNECTIONSTRINGS__DEFAULTCONNECTION"]
print(re.sub(r"Database=[^;]+", f"Database={os.environ['TEMP_DB']}", c, count=1, flags=re.I))
PY
)
TEMP_DB="$TEMP_DB" CONNECTIONSTRINGS__DEFAULTCONNECTION="$CONN" TEMP_CONN="$TEMP_CONN" \
  pg_restore --clean --if-exists --no-owner --dbname="$TEMP_CONN" "$BACKUP_FILE"
psql "$TEMP_CONN" -v ON_ERROR_STOP=1 -c 'SELECT COUNT(*) AS jobs FROM "Jobs";'
echo "Backup verification succeeded."
