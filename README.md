# TeamTrack – Employee Activity & Productivity Monitoring System

Enterprise-grade workforce activity, attendance, and application focus monitoring platform consisting of three independent components:

1. **Windows Employee Monitoring Agent** (`src/Agent/`) — Single-file self-contained `TeamTrack.exe` (C#, .NET 8, WPF system tray & status UI, Win32 `GetForegroundWindow` + `GetLastInputInfo`, DPAPI-encrypted 30-day offline queue).
2. **Central Backend API** (`src/Backend/`) — Clean Architecture ASP.NET Core Web API, PostgreSQL + EF Core, SignalR real-time hub, JWT + Role-Based Authorization (`SuperAdmin`, `Admin`, `TeamLead`, `Viewer`), CSV & Excel (`ClosedXML`) exports.
3. **Admin Dashboard** (`src/Dashboard/`) — React, Vite, TypeScript, Tailwind CSS (dark/light glassmorphism UI), Recharts, and `@microsoft/signalr`.

---

## Screen Previews

### Admin Dashboard (Overview & Real-Time Analytics)
![TeamTrack Admin Dashboard Overview](docs/images/dashboard-overview.jpg)

### Windows Monitoring Agent (System Tray & Status UI)
![TeamTrack Windows Client Agent](docs/images/client-agent.jpg)

---

## Default Admin Login Credentials

When the backend starts for the first time, it seeds a `SuperAdmin` account from `appsettings.json` / `.env`:

| Field | Default Value |
|---|---|
| **Dashboard URL** | `http://localhost:5173` (Local Dev) / `http://localhost:3000` (Docker) |
| **Backend API / Swagger** | `http://localhost:5050` / `http://localhost:5050/swagger` |
| **Email** | `admin@teamtrack.local` |
| **Password** | `Admin@TeamTrack123!` |

> **Security Note:** Change `ADMIN_PASSWORD`, `JWT_SECRET`, and `POSTGRES_PASSWORD` in `.env` (see `.env.example`) before deploying to production.

---

## Quick Start

### Option 1: Docker Compose (Recommended for Server)
```powershell
Copy-Item .env.example .env
docker compose up -d --build
```
- **Admin Dashboard:** `http://localhost:3000`
- **Backend API Health:** `http://localhost:5050/health`

### Option 2: Local Development (Without Docker)
1. **Start Backend API:**
   ```powershell
   $env:ConnectionStrings__DefaultConnection="InMemory" # or your PostgreSQL connection string
   dotnet run --project src/Backend/TeamTrack.Api/TeamTrack.Api.csproj -- --urls http://localhost:5050
   ```
2. **Start Admin Dashboard:**
   ```powershell
   cd src/Dashboard
   npm install
   npm run dev
   ```
3. **Build Single-File Client (`Installer/TeamTrack/TeamTrack.exe`):**
   ```powershell
   ./installer/build-installer.ps1
   ```

---

## Windows Client (`TeamTrack.exe`) Behavior

- **One-Click Install:** Launching `Installer/TeamTrack/TeamTrack.exe` installs the agent to `%LocalAppData%\TeamTrackApp\TeamTrack.exe`, registers Windows Auto-Start (`HKCU\...\Run`), and adds an entry in Windows **Installed Apps** (no desktop shortcut).
- **Silent System Tray:** Starts silently in the system tray; double-click the tray icon to view status or open `⚙` Settings.
- **Auto-Registration & Sequential IDs:** Automatically registers with the server on first launch and assigns sequential Employee IDs (`EMP-001`, `EMP-002`, ...) without creating duplicates.
- **30-Day Offline Queue:** Buffers encrypted activity locally (up to 30 days) when the server is offline and syncs automatically once connectivity returns.
- **Uninstall Notification:** Uninstalling via Windows **Settings → Apps → TeamTrack Monitoring Agent** notifies `POST /api/devices/uninstall`, records an audit log, and revokes the device.

---

## Testing & Documentation

```powershell
# Run all Backend & Agent unit/integration tests
dotnet test TeamTrack.sln

# Build Dashboard production bundle
cd src/Dashboard; npm run build
```

- **Architecture & Database Schema:** [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- **API Reference:** [docs/API.md](docs/API.md)
- **Deployment & Backup/Restore:** [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md)
- **Testing & QA Report:** [docs/TESTING.md](docs/TESTING.md) | [docs/TEST_REPORT.md](docs/TEST_REPORT.md)
