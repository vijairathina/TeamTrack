using Microsoft.EntityFrameworkCore;
using TeamTrack.Application.DTOs;
using TeamTrack.Application.Interfaces;
using TeamTrack.Application.Services;
using TeamTrack.Domain.Entities;
using TeamTrack.Domain.Enums;
using TeamTrack.Infrastructure.Persistence;

namespace TeamTrack.Infrastructure.Services;

public sealed class ActivityIngestionService : IActivityIngestionService
{
    private readonly TeamTrackDbContext _db;
    private readonly IRealtimeNotifier _notifier;

    public ActivityIngestionService(TeamTrackDbContext db, IRealtimeNotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    public async Task<SyncBatchResponse> IngestBatchAsync(
        Guid deviceId,
        Guid employeeId,
        SyncBatchRequest request,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var device = await _db.Devices
            .Include(d => d.Employee)
            .ThenInclude(e => e.Team)
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.EmployeeId == employeeId, ct)
            ?? throw new InvalidOperationException("Device not found.");

        var workDate = DateOnly.FromDateTime(now);
        var session = await GetOrCreateSessionAsync(employeeId, deviceId, workDate, now, ct);

        int acceptedLogin = 0, duplicateLogin = 0;
        var loginEvents = request.LoginLogoutEvents.OrderBy(e => e.OccurredAtUtc).ToList();
        if (loginEvents.Count > 0)
        {
            var incomingIds = loginEvents.Select(e => e.EventId).ToHashSet();
            var existingIds = (await _db.LoginLogoutEvents
                .Where(e => incomingIds.Contains(e.EventId))
                .Select(e => e.EventId)
                .ToListAsync(ct)).ToHashSet();

            foreach (var ev in loginEvents)
            {
                if (existingIds.Contains(ev.EventId))
                {
                    duplicateLogin++;
                    continue;
                }

                var occurredAt = DateTime.SpecifyKind(ev.OccurredAtUtc, DateTimeKind.Utc);
                _db.LoginLogoutEvents.Add(new LoginLogoutEvent
                {
                    EventId = ev.EventId,
                    EmployeeId = employeeId,
                    DeviceId = deviceId,
                    AttendanceSessionId = session.Id,
                    EventType = ev.EventType,
                    OccurredAt = occurredAt,
                    ReceivedAt = now
                });
                existingIds.Add(ev.EventId);
                acceptedLogin++;

                if (occurredAt < session.FirstLoginAt)
                {
                    session.FirstLoginAt = occurredAt;
                }

                if (ev.EventType == LoginLogoutEventType.Logout)
                {
                    session.LastLogoutAt = occurredAt;
                    session.Status = AttendanceStatus.Completed;
                }
                else if (ev.EventType is LoginLogoutEventType.Login or LoginLogoutEventType.Unlock or LoginLogoutEventType.Resume)
                {
                    if (session.Status != AttendanceStatus.Active)
                    {
                        session.Status = AttendanceStatus.Active;
                        session.LastLogoutAt = null;
                    }
                }
            }
        }

        int acceptedApp = 0, duplicateApp = 0;
        if (request.ApplicationEvents.Count > 0)
        {
            var incomingAppIds = request.ApplicationEvents.Select(e => e.EventId).ToHashSet();
            var existingAppIds = (await _db.ApplicationActivityEvents
                .Where(e => incomingAppIds.Contains(e.EventId))
                .Select(e => e.EventId)
                .ToListAsync(ct)).ToHashSet();

            var nonDupEvents = request.ApplicationEvents.Where(e => !existingAppIds.Contains(e.EventId)).ToList();
            duplicateApp = request.ApplicationEvents.Count - nonDupEvents.Count;

            if (nonDupEvents.Count > 0)
            {
                var minStart = nonDupEvents.Min(e => e.StartedAtUtc);
                var latestPriorEnd = await _db.ApplicationActivityEvents
                    .Where(e => e.DeviceId == deviceId && e.EndedAt >= minStart.AddHours(-1))
                    .MaxAsync(e => (DateTime?)e.EndedAt, ct);

                var normalized = TimeCalculationEngine.NormalizeNonOverlappingIntervals(nonDupEvents, latestPriorEnd);
                var categories = await _db.ApplicationCategories.AsNoTracking()
                    .ToDictionaryAsync(c => c.ProcessName.ToLowerInvariant(), c => c.Category, ct);

                foreach (var item in normalized)
                {
                    _db.ApplicationActivityEvents.Add(new ApplicationActivityEvent
                    {
                        EventId = item.EventId,
                        EmployeeId = employeeId,
                        DeviceId = deviceId,
                        AttendanceSessionId = session.Id,
                        ProcessName = item.ProcessName,
                        ExecutableName = item.ExecutableName,
                        StartedAt = item.StartedAtUtc,
                        EndedAt = item.EndedAtUtc,
                        DurationSeconds = item.DurationSeconds,
                        IsIdle = item.IsIdle,
                        ReceivedAt = now
                    });
                    acceptedApp++;

                    if (!item.IsIdle)
                    {
                        var itemDate = DateOnly.FromDateTime(item.StartedAtUtc);
                        var cat = categories.TryGetValue(item.ProcessName.ToLowerInvariant(), out var mapped)
                            ? mapped
                            : AppCategory.Other;

                        await UpsertActivitySummaryAsync(employeeId, itemDate, item.ProcessName, item.ExecutableName, cat, item.DurationSeconds, ct);
                    }
                    else
                    {
                        session.TotalIdleSeconds += item.DurationSeconds;
                    }
                }
            }
        }

        if (request.Heartbeat is not null)
        {
            device.LiveStatus = request.Heartbeat.LiveStatus;
            device.CurrentApplication = request.Heartbeat.CurrentProcessName;
            device.CurrentAppStartedAt = request.Heartbeat.CurrentAppStartedAtUtc;
            if (!string.IsNullOrWhiteSpace(request.Heartbeat.Location))
            {
                device.Location = request.Heartbeat.Location.Trim();
            }
            device.LastSeenAt = now;
        }
        else
        {
            device.LastSeenAt = now;
        }

        session.LastHeartbeatAt = now;
        session.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        await RecalculateSessionAndDailySummaryAsync(session, ct);

        var idleThreshold = await GetIntSettingAsync("IdleThresholdSeconds", 300, ct);

        var liveDto = new LiveEmployeeDto(
            device.EmployeeId,
            device.Employee.EmployeeCode,
            device.Employee.FullName,
            device.Employee.Department,
            device.Employee.Team?.Name,
            device.Id,
            device.DeviceName,
            device.LiveStatus,
            session.FirstLoginAt,
            device.CurrentApplication,
            device.CurrentAppStartedAt.HasValue
                ? Math.Max(0, (long)(now - device.CurrentAppStartedAt.Value).TotalSeconds)
                : 0,
            device.LastSeenAt);

        await _notifier.BroadcastEmployeeStatusAsync(liveDto, ct);

        return new SyncBatchResponse(
            acceptedLogin,
            duplicateLogin,
            acceptedApp,
            duplicateApp,
            idleThreshold,
            now);
    }

    private async Task<AttendanceSession> GetOrCreateSessionAsync(
        Guid employeeId,
        Guid deviceId,
        DateOnly workDate,
        DateTime now,
        CancellationToken ct)
    {
        var session = await _db.AttendanceSessions
            .FirstOrDefaultAsync(s => s.EmployeeId == employeeId && s.DeviceId == deviceId && s.WorkDate == workDate, ct);

        if (session is not null)
        {
            return session;
        }

        session = new AttendanceSession
        {
            EmployeeId = employeeId,
            DeviceId = deviceId,
            WorkDate = workDate,
            FirstLoginAt = now,
            LastHeartbeatAt = now,
            Status = AttendanceStatus.Active
        };
        _db.AttendanceSessions.Add(session);
        await _db.SaveChangesAsync(ct);
        return session;
    }

    private async Task UpsertActivitySummaryAsync(
        Guid employeeId,
        DateOnly workDate,
        string processName,
        string executableName,
        AppCategory category,
        long durationSeconds,
        CancellationToken ct)
    {
        var summary = await _db.ActivitySummaries.FirstOrDefaultAsync(
            s => s.EmployeeId == employeeId && s.WorkDate == workDate && s.ProcessName == processName, ct);

        if (summary is null)
        {
            summary = new ActivitySummary
            {
                EmployeeId = employeeId,
                WorkDate = workDate,
                ProcessName = processName,
                ExecutableName = executableName,
                Category = category,
                TotalFocusedSeconds = durationSeconds,
                SessionCount = 1,
                UpdatedAt = DateTime.UtcNow
            };
            _db.ActivitySummaries.Add(summary);
        }
        else
        {
            summary.TotalFocusedSeconds += durationSeconds;
            summary.SessionCount += 1;
            summary.Category = category;
            summary.UpdatedAt = DateTime.UtcNow;
        }
    }

    private async Task RecalculateSessionAndDailySummaryAsync(AttendanceSession session, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sessionEvents = await _db.LoginLogoutEvents
            .AsNoTracking()
            .Where(e => e.AttendanceSessionId == session.Id)
            .ToListAsync(ct);

        var (lockedSeconds, breakSeconds) = TimeCalculationEngine.CalculateLockedAndBreakSeconds(
            sessionEvents, session.LastLogoutAt ?? now);

        session.TotalLockedSeconds = lockedSeconds;
        session.BreakSeconds = breakSeconds;
        session.TotalSessionSeconds = TimeCalculationEngine.CalculateLoginDurationSeconds(
            session.FirstLoginAt, session.LastLogoutAt, now);
        session.TotalActiveSeconds = TimeCalculationEngine.CalculateActiveDurationSeconds(
            session.TotalSessionSeconds, session.TotalIdleSeconds, session.TotalLockedSeconds);

        var topApp = await _db.ActivitySummaries
            .AsNoTracking()
            .Where(a => a.EmployeeId == session.EmployeeId && a.WorkDate == session.WorkDate)
            .OrderByDescending(a => a.TotalFocusedSeconds)
            .Select(a => a.ProcessName)
            .FirstOrDefaultAsync(ct);

        var daily = await _db.DailyEmployeeSummaries.FirstOrDefaultAsync(
            d => d.EmployeeId == session.EmployeeId && d.WorkDate == session.WorkDate, ct);

        if (daily is null)
        {
            daily = new DailyEmployeeSummary
            {
                EmployeeId = session.EmployeeId,
                WorkDate = session.WorkDate
            };
            _db.DailyEmployeeSummaries.Add(daily);
        }

        daily.FirstLoginAt = session.FirstLoginAt;
        daily.LastLogoutAt = session.LastLogoutAt;
        daily.TotalLoggedInSeconds = session.TotalSessionSeconds;
        daily.TotalActiveSeconds = session.TotalActiveSeconds;
        daily.TotalIdleSeconds = session.TotalIdleSeconds;
        daily.TotalLockedSeconds = session.TotalLockedSeconds;
        daily.TopApplication = topApp;
        daily.UpdatedAt = now;

        await _db.SaveChangesAsync(ct);
    }

    private async Task<int> GetIntSettingAsync(string key, int fallback, CancellationToken ct)
    {
        var val = await _db.SystemSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);
        return int.TryParse(val, out var parsed) ? parsed : fallback;
    }
}
