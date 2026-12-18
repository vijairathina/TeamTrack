$ErrorActionPreference = "Stop"
Write-Host "Generating idempotent PostgreSQL migration SQL script..."
dotnet ef migrations script --idempotent `
  --project src/Backend/TeamTrack.Infrastructure/TeamTrack.Infrastructure.csproj `
  --startup-project src/Backend/TeamTrack.Api/TeamTrack.Api.csproj `
  --output deploy/postgres/init.sql
Write-Host "Migration script written to deploy/postgres/init.sql"
