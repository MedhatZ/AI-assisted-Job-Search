#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

: "${CONNECTIONSTRINGS__DEFAULTCONNECTION:?required}"
: "${JWT_SIGNING_KEY:?required}"
: "${APP_DOMAIN:?required}"

echo "1) Backup database"
./scripts/backup-db.sh || echo "WARN: backup script failed or pg_dump missing"

echo "2) Apply migrations"
dotnet ef database update --project src/JobAgent.Infrastructure --startup-project src/JobAgent.Api

echo "3) Start production stack"
docker compose -f docker-compose.production.yml up -d --build

echo "4) Wait for readiness"
for i in $(seq 1 30); do
  if curl -fsS "https://${APP_DOMAIN}/health/ready" || curl -fsS "http://localhost:5186/health/ready"; then
    echo "Ready"
    exit 0
  fi
  sleep 2
done
echo "Readiness check timed out" >&2
exit 1
