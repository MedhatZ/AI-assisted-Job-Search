# Deployment

Production path uses HTTPS via Caddy (`deploy/Caddyfile` + `docker-compose.production.yml`).

## Required secrets (environment only)

- `CONNECTIONSTRINGS__DEFAULTCONNECTION`
- `JWT_SIGNING_KEY`
- `APP_DOMAIN`
- `CORS_ORIGIN` / `VITE_API_BASE_URL`
- Optional: `Mailbox__GoogleClientId/Secret`, `Mailbox__MicrosoftClientId/Secret`, `AI__ApiKey`

See `.env.production.example`.

## Steps

1. Copy `.env.production.example` → `.env.production` and fill secrets.
2. `dotnet ef database update --project src/JobAgent.Infrastructure --startup-project src/JobAgent.Api`
3. `./scripts/deploy-production.sh` (or `.ps1`)
4. Confirm `https://$APP_DOMAIN/health/ready` and `/api/operations/release-readiness`

`Database__AutoMigrate` must remain `false` in production. Apply migrations explicitly before starting new containers.

Forwarded headers are enabled so OAuth redirect URLs use the external HTTPS scheme behind Caddy.

Data Protection keys persist under `DataProtection__KeysPath` (`/app/dp-keys` volume).

Safe defaults are forced in compose:

- `ExternalSubmissionEnabled=false`
- `ProductionTest__Enabled=true`
- `DryRunByDefault=true`
- `AutoSubmitEnabled=false`
- `Mailbox__AutoConfirmOutcomes=false`
- `Mailbox__UseMockProvider=false`

Related docs: [OAUTH-GOOGLE.md](OAUTH-GOOGLE.md), [OAUTH-MICROSOFT.md](OAUTH-MICROSOFT.md), [BACKUP-RESTORE.md](BACKUP-RESTORE.md), [OPERATIONS.md](OPERATIONS.md), [RELEASE-CHECKLIST.md](RELEASE-CHECKLIST.md), [ROLLBACK.md](ROLLBACK.md).
