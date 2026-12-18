# TeamTrack – Solution Architecture & Implementation Roadmap

## 1. System Overview

TeamTrack is an enterprise-grade employee activity & productivity monitoring system built with three independent, loosely coupled applications:

1. **Employee Monitoring Agent** (`src/Agent/`): Lightweight Windows Desktop / Background Service application (C#, .NET 8/10, WPF system tray & status UI, Win32 APIs).
2. **Central Backend** (`src/Backend/`): ASP.NET Core Web API following Clean Architecture (`Domain`, `Application`, `Infrastructure`, `Api`, `Tests`), PostgreSQL + EF Core, SignalR, JWT & Role-Based Authorization.
3. **Admin Dashboard** (`src/Dashboard/`): React + Vite + TypeScript + Tailwind CSS + Recharts + `@microsoft/signalr` web application.

> **Note on .NET SDK**: The solution targets `net8.0` (LTS) so it builds and runs on the installed .NET 8.0.400 SDK, and is structured for seamless retargeting to `net10.0` by updating `<TargetFramework>` in `.csproj` / `Directory.Build.props`.

---

## 2. Folder Structure

```text
TeamTrack/
├── TeamTrack.sln
├── Directory.Build.props
├── .env.example
├── docker-compose.yml
├── README.md
├── docs/
│   ├── ARCHITECTURE.md
│   ├── API.md
│   ├── DEPLOYMENT.md
│   └── TESTING.md
├── deploy/
│   ├── postgres/
│   │   └── init.sql
│   ├── scripts/
│   │   ├── backup-db.ps1
│   │   ├── restore-db.ps1
│   │   └── migrate.ps1
│   └── nginx/
│       └── nginx.conf
├── installer/
│   ├── TeamTrackAgent.iss          # Inno Setup script for Windows Agent installer
│   └── build-installer.ps1         # Publishes self-contained agent & builds installer
└── src/
    ├── Backend/
    │   ├── TeamTrack.Domain/       # Entities, Enums, ValueObjects, Domain Interfaces
    │   ├── TeamTrack.Application/  # DTOs, Services, Calculation Engine, Validators
    │   ├── TeamTrack.Infrastructure/ # EF Core DbContext, Migrations, Repositories, Export
    │   ├── TeamTrack.Api/          # Controllers, SignalR Hubs, Middleware, Program.cs
    │   └── TeamTrack.Tests/        # xUnit unit & calculation tests
    ├── Agent/
    │   ├── TeamTrack.Agent.Core/   # Win32 monitors, State machine, Encrypted Queue, Sync
    │   ├── TeamTrack.Agent.App/    # WPF System Tray, Status Window, BackgroundService
    │   └── TeamTrack.Agent.Tests/  # Unit tests for agent state machine & queue
    └── Dashboard/
        ├── package.json
        ├── vite.config.ts
        ├── tailwind.config.js
        └── src/
            ├── api/                # Typed Axios/fetch client & SignalR hook
            ├── components/         # Layout, ThemeToggle, GlassCard, StatusBadge
            ├── pages/              # Overview, LiveMonitoring, Attendance, Analytics, EmployeeDetail, Reports, Settings
            └── types/              # Shared TypeScript interfaces
```

---

## 3. Database Schema (PostgreSQL)

All timestamps are stored as `timestamptz` (UTC). All tables include `CreatedAt` and `UpdatedAt` where mutable.

1. **`Roles`**: `Id`, `Name` (`SuperAdmin`, `Admin`, `TeamLead`, `Viewer`), `Description`
2. **`Users`**: `Id`, `Email` (unique), `PasswordHash`, `FullName`, `RoleId` (FK), `IsActive`, `LastLoginAt`, `CreatedAt`
3. **`Teams`**: `Id`, `Name` (unique), `Description`, `ManagerEmployeeId`, `CreatedAt`
4. **`Employees`**: `Id`, `EmployeeCode` (unique, e.g. `EMP-1001`), `FullName`, `Email` (unique), `Department`, `JobTitle`, `TeamId` (FK), `UserId` (nullable FK), `IsActive`, `Timezone`, `CreatedAt`
5. **`Devices`**: `Id`, `MachineId` (unique hardware fingerprint), `DeviceName`, `OsVersion`, `AgentVersion`, `EmployeeId` (FK), `Status` (`Pending`, `Approved`, `Revoked`), `LastSeenAt`, `ApprovedByUserId`, `ApprovedAt`, `CreatedAt`
6. **`DeviceRegistrations`**: `Id`, `MachineId`, `DeviceName`, `RequestedByEmail`, `EmployeeId` (nullable FK), `RegistrationTokenHash`, `Status` (`Pending`, `Approved`, `Rejected`), `ReviewedByUserId`, `ReviewedAt`, `Notes`, `CreatedAt`
7. **`AttendanceSessions`**: `Id`, `EmployeeId` (FK), `DeviceId` (FK), `WorkDate` (date), `FirstLoginAt`, `LastLogoutAt`, `TotalSessionSeconds`, `TotalActiveSeconds`, `TotalIdleSeconds`, `TotalLockedSeconds`, `BreakSeconds`, `Status` (`Active`, `Completed`, `ClosedByTimeout`), `LastHeartbeatAt`
8. **`LoginLogoutEvents`**: `Id`, `EventId` (unique UUID for idempotency), `EmployeeId` (FK), `DeviceId` (FK), `AttendanceSessionId` (FK), `EventType` (`Login`, `Logout`, `Lock`, `Unlock`, `Sleep`, `Resume`), `OccurredAt` (UTC), `ReceivedAt` (UTC)
9. **`ApplicationActivityEvents`**: `Id`, `EventId` (unique UUID for idempotency), `EmployeeId` (FK), `DeviceId` (FK), `AttendanceSessionId` (FK), `ProcessName`, `ExecutableName`, `StartedAt` (UTC), `EndedAt` (UTC), `DurationSeconds`, `IsIdle`, `ReceivedAt` (UTC)
10. **`ApplicationCategories`**: `Id`, `ProcessName` (unique, lowercase), `DisplayName`, `Category` (`Development`, `Communication`, `OfficeAndAdmin`, `Design`, `Browser`, `Other`), `UpdatedByUserId`, `UpdatedAt`
11. **`ActivitySummaries`**: `Id`, `EmployeeId` (FK), `WorkDate` (date), `ProcessName`, `ExecutableName`, `Category`, `TotalFocusedSeconds`, `SessionCount` (Unique on `EmployeeId, WorkDate, ProcessName`)
12. **`DailyEmployeeSummaries`**: `Id`, `EmployeeId` (FK), `WorkDate` (date), `FirstLoginAt`, `LastLogoutAt`, `TotalLoggedInSeconds`, `TotalActiveSeconds`, `TotalIdleSeconds`, `TotalLockedSeconds`, `TopApplication`, `UpdatedAt` (Unique on `EmployeeId, WorkDate`)
13. **`AuditLogs`**: `Id`, `ActorUserId` (nullable FK), `ActorEmail`, `Action`, `EntityType`, `EntityId`, `DetailsJson`, `IpAddress`, `OccurredAt`
14. **`SystemSettings`**: `Id`, `Key` (unique), `Value`, `Description`, `UpdatedAt` (e.g., `IdleThresholdSeconds`, `DataRetentionDays`, `HeartbeatTimeoutSeconds`)

---

## 4. Accurate Time Calculation Rules

- **Idempotency**: Every event carries a client-generated `EventId` (GUID). Duplicate `EventId`s are ignored on ingestion.
- **Non-overlapping Application Sessions**: Before inserting/aggregating `ApplicationActivityEvents` for a device, intervals are clamped and non-overlapping (`StartedAt < EndedAt`, clipped against any prior interval).
- **Active vs. Idle vs. Locked**:
  - `TotalSessionSeconds = LastLogoutAt - FirstLoginAt` (or `Now - FirstLoginAt` if active).
  - `TotalActiveSeconds = Max(0, TotalSessionSeconds - TotalIdleSeconds - TotalLockedSeconds)`.
  - `BreakSeconds = TotalLockedSeconds` (configurable/tracked from Lock→Unlock or Sleep→Resume gaps within the workday).
- **Missing Logout / Unexpected Shutdown**: A background hosted service (`SessionTimeoutWorker`) periodically checks `AttendanceSessions` where `Status == Active` and `LastHeartbeatAt < UtcNow - HeartbeatTimeoutSeconds` (default 5 minutes), closing the session at `LastHeartbeatAt` with `Status = ClosedByTimeout`.

---

## 5. Implementation Roadmap

- **Phase 1**: Solution setup, Domain entities, EF Core DbContext & PostgreSQL schema, JWT Auth & RBAC, Employee/Team/Device registration APIs.
- **Phase 2**: Windows Monitoring Agent (Win32 Foreground App, `GetLastInputInfo` idle detection, `SystemEvents` login/lock/sleep, DPAPI-encrypted local queue, background sync worker, WPF Tray & Status UI).
- **Phase 3**: Backend Event Ingestion (batch sync, deduplication, non-overlapping interval clamping), Server-side Aggregation, SignalR `MonitoringHub` real-time broadcasts, Data Retention & Session Timeout background services.
- **Phase 4**: React Admin Dashboard (Dark/Light glassmorphism UI, Overview, Live Monitoring via SignalR, Attendance, App Analytics + Category Config, Employee Details).
- **Phase 5**: Reports + Excel (`ClosedXML`) & CSV export, Windows Agent Inno Setup installer, Docker Compose, deployment/testing docs, and full test verification.
