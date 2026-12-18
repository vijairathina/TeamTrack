param(
    [Parameter(Mandatory = $true)][string]$BackupFile,
    [string]$ContainerName = "teamtrack-postgres",
    [string]$Database = "teamtrack",
    [string]$Username = "teamtrack_user"
)
$ErrorActionPreference = "Stop"
Get-Content $BackupFile -Raw | docker exec -i $ContainerName psql -U $Username -d $Database
Write-Host "Database restored from $BackupFile"
