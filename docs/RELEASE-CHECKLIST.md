# Release checklist

- [ ] Secrets set via environment (JWT, DB, OAuth, OpenAI if enabled) — not committed
- [ ] HTTPS reverse proxy active (`APP_DOMAIN`)
- [ ] `DataProtection__KeysPath` volume mounted and writable
- [ ] DB backup created and checksum recorded
- [ ] `dotnet ef database update` applied (`Database__AutoMigrate=false`)
- [ ] `/health/ready` returns healthy
- [ ] `/api/operations/release-readiness` is Ready or Warning (no Blocked)
- [ ] Owner login works
- [ ] Mailbox: mock OR live OAuth tested; AutoConfirm=false
- [ ] Daily Agent / discovery smoke without submission
- [ ] `ExternalSubmissionEnabled=false`
- [ ] `ProductionTest__Enabled=true` for initial soak
- [ ] No Critical alerts open
- [ ] CI green on release tag
