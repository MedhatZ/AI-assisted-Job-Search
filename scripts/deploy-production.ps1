param()
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")

if (-not $env:CONNECTIONSTRINGS__DEFAULTCONNECTION) { throw "CONNECTIONSTRINGS__DEFAULTCONNECTION required" }
if (-not $env:JWT_SIGNING_KEY) { throw "JWT_SIGNING_KEY required" }
if (-not $env:APP_DOMAIN) { throw "APP_DOMAIN required" }

Write-Host "1) Backup database"
try { & .\scripts\backup-db.ps1 } catch { Write-Warning $_.Exception.Message }

Write-Host "2) Apply migrations"
dotnet ef database update --project src/JobAgent.Infrastructure --startup-project src/JobAgent.Api

Write-Host "3) Start production stack"
docker compose -f docker-compose.production.yml up -d --build

Write-Host "4) Readiness"
$ok = $false
1..30 | ForEach-Object {
  try {
    Invoke-WebRequest -UseBasicParsing "http://localhost:5186/health/ready" | Out-Null
    $ok = $true
  } catch { Start-Sleep -Seconds 2 }
}
if (-not $ok) { throw "Readiness check timed out" }
Write-Host "Deploy complete"
