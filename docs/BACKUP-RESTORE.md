# Backup and restore

## Manual

```bash
# PowerShell
$env:CONNECTIONSTRINGS__DEFAULTCONNECTION="Host=...;Database=jobagent;Username=...;Password=..."
./scripts/backup-db.ps1

# Bash
export CONNECTIONSTRINGS__DEFAULTCONNECTION="..."
./scripts/backup-db.sh
```

Restore:

```bash
./scripts/restore-db.ps1 -BackupFile backups/....dump
# or
./scripts/restore-db.sh backups/....dump
```

## Scheduled (Hangfire)

```bash
Backup__Enabled=true
Backup__Cron=0 2 * * *
Backup__RetentionDays=14
Backup__Path=/app/backups
```

`BackupJob` runs `pg_dump`, stores `BackupRecord` with size + SHA-256 checksum, and raises a Critical alert on failure.

Optional encryption: set `Backup__Encrypt=true` only when an external encrypting wrapper/secret is configured; otherwise leave false and protect the backup volume.

## Verification

```bash
./scripts/verify-backup.ps1 -BackupFile path.dump
./scripts/verify-backup.sh path.dump
```

Creates a temporary database, restores, and runs basic connectivity checks when `pg_restore`/`psql` are available.

## What to back up

1. PostgreSQL (pg_dump)
2. File storage volume (`FileStorage__RootPath`)
3. Data Protection keys (`DataProtection__KeysPath`)
