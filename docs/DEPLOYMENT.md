# TeamTrack Deployment Guide

## 1. Central Server (Docker Compose)

1. Copy `.env.example` to `.env` and set strong secrets (`POSTGRES_PASSWORD`, `JWT_SECRET`, `ADMIN_PASSWORD`).
2. Start PostgreSQL, Central API, and Admin Dashboard:
   ```powershell
   docker compose up -d --build
   ```
3. Verify health:
   - API Health: `http://localhost:5050/health`
   - Admin Dashboard: `http://localhost:3000`

> **Production HTTPS**: Terminate TLS in front of the API and Dashboard using Nginx, Caddy, or IIS with a valid corporate SSL certificate. Configure the Windows Agent `BackendUrl` to `https://teamtrack.company.com`.

## 2. Database Migrations, Backup & Restore

- Generate idempotent SQL migration script:
  ```powershell
  ./deploy/scripts/migrate.ps1
  ```
- Backup PostgreSQL:
  ```powershell
  ./deploy/scripts/backup-db.ps1
  ```
- Restore PostgreSQL:
  ```powershell
  ./deploy/scripts/restore-db.ps1 -BackupFile backups/teamtrack-YYYYMMDD-HHMMSS.sql
  ```

## 3. Windows Monitoring Agent Deployment

1. Publish the self-contained Windows x64 Agent and build the Inno Setup installer:
   ```powershell
   ./installer/build-installer.ps1
   ```
2. Distribute `dist/installer/TeamTrackAgentSetup-1.0.0.exe` to company-authorized Windows workstations.
3. On first launch, open the TeamTrack system tray icon -> enter the Backend URL and Employee Email -> click **Register / Refresh Authorization**.
4. Approve the device in the Admin Dashboard under **Devices & Team** -> click **Register / Refresh Authorization** on the agent to retrieve the device API key.
