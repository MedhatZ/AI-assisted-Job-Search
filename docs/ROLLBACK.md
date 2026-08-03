# Rollback

## Application

1. Keep previous image tags (`jobagent-api:<prev>`, `jobagent-web:<prev>`).
2. Point compose/registry back to previous tags.
3. Restart API/web (and proxy if needed).
4. Confirm `/health/ready` and login.

## Database

Do **not** auto-rollback EF migrations.

1. Restore from the pre-deploy `pg_dump` backup into a new database or replace after maintenance window.
2. Point connection string at restored DB only after integrity checks.
3. Prefer forward-compatible migrations going forward.

## Data Protection keys

Never discard the `dp-keys` volume when rolling back if encrypted mailbox tokens must remain readable.
