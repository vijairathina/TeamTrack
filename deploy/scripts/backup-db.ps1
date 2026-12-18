param(
    [string]$ContainerName = "teamtrack-postgres",
    [string]$Database = "teamtrack",
    [string]$Username = "teamtrack_user",
    [string]$OutputDir = "backups"
)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$outFile = Join-Path $OutputDir "teamtrack-$timestamp.sql"

docker exec $ContainerName pg_dump -U $Username -d $Database -F p > $outFile
Write-Host "Database backup saved to $outFile"
