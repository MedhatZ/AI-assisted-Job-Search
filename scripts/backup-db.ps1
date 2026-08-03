$ErrorActionPreference = 'Stop'
if (-not $env:CONNECTIONSTRINGS__DEFAULTCONNECTION) { throw 'Set CONNECTIONSTRINGS__DEFAULTCONNECTION.' }
$out = Join-Path ($env:BACKUP_DIR ?? '.') ("jobagent-{0}.dump" -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
pg_dump --format=custom --file $out $env:CONNECTIONSTRINGS__DEFAULTCONNECTION
Write-Host "Backup written to $out"
