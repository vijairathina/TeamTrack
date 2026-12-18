# TeamTrack Central API Reference

Base URL: `https://your-server:5050` (Development: `http://localhost:5050`)
Interactive OpenAPI / Swagger UI is available at `/swagger` in Development mode.

## Authentication
- `POST /api/auth/login` — Authenticate with email & password, returns JWT Bearer token.
- `GET /api/auth/me` — Returns authenticated user profile.
- `POST /api/auth/users` — Create a new admin/lead/viewer user (`SuperAdmin`, `Admin`).

## Organization
- `GET /api/teams` | `POST /api/teams` — List or create teams.
- `GET /api/employees` | `POST /api/employees` | `PUT /api/employees/{id}` — Manage employees.

## Device Registration & Authorization
- `POST /api/devices/register` — Agent submits `machineId`, `deviceName`, `osVersion`, `agentVersion`, `employeeEmail`.
- `GET /api/devices/registrations/pending` — List pending registrations (`SuperAdmin`, `Admin`).
- `POST /api/devices/registrations/{id}/approve` — Approve registration, bind to employee, issue device API key.
- `POST /api/devices/registrations/{id}/reject` — Reject registration.
- `GET /api/devices` — List registered devices.
- `POST /api/devices/{id}/revoke` — Revoke device authorization immediately.

## Agent Activity Ingestion
- `POST /api/agent/sync`
  - Required Headers: `X-Device-MachineId`, `X-Device-ApiKey`
  - Body: `{ machineId, heartbeat, loginLogoutEvents[], applicationEvents[] }`
  - Idempotent via `EventId` (GUID); non-overlapping intervals enforced server-side.

## Dashboard & Analytics
- `GET /api/dashboard/overview?date=YYYY-MM-DD`
- `GET /api/dashboard/live?teamId=`
- `GET /api/dashboard/attendance?fromDate=&toDate=&employeeId=&teamId=`
- `GET /api/dashboard/applications?fromDate=&toDate=&employeeId=&teamId=`
- `GET /api/dashboard/categories/breakdown?fromDate=&toDate=&employeeId=&teamId=`
- `GET /api/dashboard/trends?fromDate=&toDate=&employeeId=&teamId=`
- `GET /api/dashboard/categories` | `PUT /api/dashboard/categories`
- `GET /api/dashboard/employees/{employeeId}?fromDate=&toDate=`
- `GET /api/dashboard/audit-logs?take=100`
- `GET /api/dashboard/settings` | `PUT /api/dashboard/settings`

## Reports & Export
- `GET /api/reports?fromDate=&toDate=&employeeId=&teamId=&processName=`
- `GET /api/reports/export/csv?...`
- `GET /api/reports/export/excel?...`

## Real-Time SignalR Hub
- Hub URL: `/hubs/monitoring` (JWT passed via `access_token` query parameter)
- Server events: `EmployeeStatusUpdated`, `OverviewUpdated`

## Health Check
- `GET /health` — Verifies API & PostgreSQL database connectivity.
