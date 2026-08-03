param([Parameter(Mandatory = $true)][string]$BackupFile)
$ErrorActionPreference = 'Stop'
if (-not $env:CONNECTIONSTRINGS__DEFAULTCONNECTION) { throw 'Set CONNECTIONSTRINGS__DEFAULTCONNECTION.' }
pg_restore --clean --if-exists --no-owner --dbname $env:CONNECTIONSTRINGS__DEFAULTCONNECTION $BackupFile
