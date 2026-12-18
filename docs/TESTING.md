# TeamTrack Testing Documentation

## 1. Automated Unit & Integration Tests

### Backend (`TeamTrack.Tests`)
- **TimeCalculationEngineTests**:
  - `NormalizeNonOverlappingIntervals_ClipsOverlappingSessions`: Verifies overlapping foreground app intervals are clipped and zero/negative intervals are discarded.
  - `CalculateActiveDurationSeconds_SubtractsIdleAndLocked`: Verifies `Active = Total - Idle - Locked`.
  - `CalculateActiveDurationSeconds_ClampsAtZero`: Verifies negative clamping guard.
  - `CalculateLockedAndBreakSeconds_ComputesLockAndSleepIntervals`: Verifies Lock/Unlock and Sleep/Resume break duration calculation.
- **IngestionAndExportTests**:
  - `IngestBatchAsync_DeduplicatesRepeatedEventIds_AndAggregatesSummaries`: Verifies idempotent `EventId` deduplication and `ActivitySummaries` upsert.
  - `ReportExportService_GeneratesNonEmptyCsvAndExcel`: Verifies CSV and ClosedXML `.xlsx` binary generation.

Run with:
```powershell
dotnet test src/Backend/TeamTrack.Tests/TeamTrack.Tests.csproj
```

### Windows Agent (`TeamTrack.Agent.Tests`)
- **ActivityTrackerEngineTests**:
  - `Sample_EmitsNonOverlappingEvents_OnAppSwitchAndIdleTransition`: Verifies foreground app switch and idle threshold transition behavior.
  - `EncryptedStorageService_RoundTripsQueueAndConfig`: Verifies Windows DPAPI encryption/decryption of queued events and device credentials.

Run with:
```powershell
dotnet test src/Agent/TeamTrack.Agent.Tests/TeamTrack.Agent.Tests.csproj
```

## 2. Security & Privacy Verification Checklist
- [x] No keylogging (`SetWindowsHookEx` / `WH_KEYBOARD_LL` not used).
- [x] No screenshot capture (`BitBlt` / `CopyFromScreen` not used).
- [x] No window titles, document names, clipboard, or browser URLs collected (only `Process.ProcessName` and `MainModule` executable filename).
- [x] Local queue and device API key encrypted at rest using Windows DPAPI (`ProtectedData.Protect`).
- [x] Device authorization enforced via `X-Device-MachineId` + SHA-256 hashed `X-Device-ApiKey`.
- [x] Admin endpoints protected by JWT Bearer + Role-Based Authorization (`SuperAdmin`, `Admin`, `TeamLead`, `Viewer`).
- [x] All administrative mutations recorded in `audit_logs`.
