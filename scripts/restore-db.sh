#!/usr/bin/env sh
set -eu
: "${CONNECTIONSTRINGS__DEFAULTCONNECTION:?Set CONNECTIONSTRINGS__DEFAULTCONNECTION}"
: "${1:?Pass the backup file path}"
pg_restore --clean --if-exists --no-owner --dbname "$CONNECTIONSTRINGS__DEFAULTCONNECTION" "$1"
