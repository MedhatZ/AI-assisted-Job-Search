param(
  [Parameter(Mandatory = $true)][string]$BackupFile,
  [string]$ConnectionString = $env:CONNECTIONSTRINGS__DEFAULTCONNECTION,
  [string]$TempDatabase = ("jobagent_verify_" + [guid]::NewGuid().ToString("N").Substring(0, 8))
)

if (-not $ConnectionString) { throw "CONNECTIONSTRINGS__DEFAULTCONNECTION is required." }
if (-not (Get-Command pg_restore -ErrorAction SilentlyContinue)) { throw "pg_restore is not available." }
if (-not (Get-Command psql -ErrorAction SilentlyContinue)) { throw "psql is not available." }
if (-not (Test-Path $BackupFile)) { throw "Backup file not found: $BackupFile" }

Write-Host "Creating temp database $TempDatabase"
$env:PGPASSWORD = $null
& psql $ConnectionString -v ON_ERROR_STOP=1 -c "CREATE DATABASE `"$TempDatabase`";"
try {
  $tempConn = ($ConnectionString -replace "Database=[^;]+", "Database=$TempDatabase")
  & pg_restore --clean --if-exists --no-owner --dbname=$tempConn $BackupFile
  & psql $tempConn -v ON_ERROR_STOP=1 -c "SELECT COUNT(*) AS jobs FROM \"Jobs\";"
  Write-Host "Backup verification succeeded."
}
finally {
  & psql $ConnectionString -v ON_ERROR_STOP=1 -c "DROP DATABASE IF EXISTS `"$TempDatabase`";"
}
