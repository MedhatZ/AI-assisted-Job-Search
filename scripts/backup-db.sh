#!/usr/bin/env sh
set -eu
: "${CONNECTIONSTRINGS__DEFAULTCONNECTION:?Set CONNECTIONSTRINGS__DEFAULTCONNECTION}"
output_dir="${BACKUP_DIR:-.}"
output="$output_dir/jobagent-$(date +%Y%m%d-%H%M%S).dump"
pg_dump --format=custom --file "$output" "$CONNECTIONSTRINGS__DEFAULTCONNECTION"
printf 'Backup written to %s\n' "$output"
